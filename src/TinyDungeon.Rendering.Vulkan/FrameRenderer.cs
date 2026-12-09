using Silk.NET.Vulkan;
using Semaphore = Silk.NET.Vulkan.Semaphore;

namespace TinyDungeon.Rendering.Vulkan;

/// <summary>
/// Runs the per-frame loop: acquire an image, record commands, submit, present.
/// Owns the <see cref="Swapchain"/> and rebuilds it when needed.
/// </summary>
/// <remarks>
/// <para>
/// Up to <see cref="FramesInFlight"/> frames are in progress at once. Each has its own command buffer,
/// "image available" semaphore and fence. The CPU only waits when it is about to reuse a frame's resources.
/// </para>
/// <para>
/// The "render finished" semaphores are created per <em>swapchain image</em>, not per frame. The present
/// engine may still be waiting on a semaphore after the frame's fence signals; only when the same image is
/// acquired again is that semaphore known to be free.
/// </para>
/// </remarks>
public sealed unsafe class FrameRenderer : IDisposable
{
    /// <summary>Maximum number of frames the CPU may record ahead of the GPU.</summary>
    public const int FramesInFlight = 2;

    private readonly VulkanContext _ctx;
    private readonly CommandPool _commandPool;
    private readonly CommandBuffer[] _commandBuffers = new CommandBuffer[FramesInFlight];
    private readonly Semaphore[] _imageAvailable = new Semaphore[FramesInFlight];
    private readonly Fence[] _inFlight = new Fence[FramesInFlight];
    private Semaphore[] _renderFinished = []; // one per swapchain image
    private int _frame;
    private uint _width;
    private uint _height;
    private bool _needsRecreate;

    /// <summary>Creates the command pool, sync objects and the first swapchain.</summary>
    /// <param name="ctx">Device to render with.</param>
    /// <param name="width">Initial framebuffer width in pixels.</param>
    /// <param name="height">Initial framebuffer height in pixels.</param>
    /// <exception cref="VulkanException">A Vulkan call failed.</exception>
    public FrameRenderer(VulkanContext ctx, uint width, uint height)
    {
        _ctx = ctx;
        _width = width;
        _height = height;
        var vk = ctx.Vk;

        var poolInfo = new CommandPoolCreateInfo
        {
            SType = StructureType.CommandPoolCreateInfo,
            Flags = CommandPoolCreateFlags.ResetCommandBufferBit,
            QueueFamilyIndex = ctx.GraphicsQueueFamily,
        };
        VkCheck.Ok(vk.CreateCommandPool(ctx.Device, in poolInfo, null, out _commandPool), "vkCreateCommandPool");

        var allocInfo = new CommandBufferAllocateInfo
        {
            SType = StructureType.CommandBufferAllocateInfo,
            CommandPool = _commandPool,
            Level = CommandBufferLevel.Primary,
            CommandBufferCount = FramesInFlight,
        };
        fixed (CommandBuffer* p = _commandBuffers)
        {
            VkCheck.Ok(vk.AllocateCommandBuffers(ctx.Device, in allocInfo, p), "vkAllocateCommandBuffers");
        }

        var semaphoreInfo = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
        var fenceInfo = new FenceCreateInfo { SType = StructureType.FenceCreateInfo, Flags = FenceCreateFlags.SignaledBit };
        for (var i = 0; i < FramesInFlight; i++)
        {
            VkCheck.Ok(vk.CreateSemaphore(ctx.Device, in semaphoreInfo, null, out _imageAvailable[i]), "vkCreateSemaphore");
            VkCheck.Ok(vk.CreateFence(ctx.Device, in fenceInfo, null, out _inFlight[i]), "vkCreateFence");
        }

        Swapchain = new Swapchain(ctx, width, height);
        CreatePerImageSemaphores();
    }

    /// <summary>
    /// The current swapchain. It is replaced on resize, so don't cache it (or its render pass) across frames
    /// without handling recreation.
    /// </summary>
    public Swapchain Swapchain { get; private set; }

    /// <summary>Records the new framebuffer size; the swapchain is rebuilt at the start of the next frame.</summary>
    /// <param name="width">New width in pixels; 0 pauses rendering (minimised).</param>
    /// <param name="height">New height in pixels; 0 pauses rendering (minimised).</param>
    public void Resize(uint width, uint height)
    {
        _width = width;
        _height = height;
        _needsRecreate = true;
    }

    /// <summary>
    /// Renders and presents one frame: acquires an image, clears it, lets <paramref name="record"/> add draw
    /// commands inside the render pass, then submits and presents.
    /// </summary>
    /// <param name="clearColor">Color the image is cleared to.</param>
    /// <param name="record">
    /// Optional callback that records draw commands. It receives the command buffer (already inside the render pass)
    /// and the current swapchain.
    /// </param>
    /// <remarks>
    /// Skips the frame while minimised. If the swapchain is out of date, it is rebuilt and the frame is skipped.
    /// </remarks>
    /// <exception cref="VulkanException">Acquiring, submitting or presenting failed with an unexpected error.</exception>
    public void DrawFrame(Color clearColor, Action<CommandBuffer, Swapchain>? record)
    {
        if (_width == 0 || _height == 0)
        {
            return; // minimised
        }
        if (_needsRecreate)
        {
            RecreateSwapchain();
        }

        var vk = _ctx.Vk;
        var fence = _inFlight[_frame];
        vk.WaitForFences(_ctx.Device, 1, in fence, true, ulong.MaxValue);

        uint imageIndex = 0;
        var acquire = _ctx.KhrSwapchain.AcquireNextImage(_ctx.Device, Swapchain.Handle, ulong.MaxValue, _imageAvailable[_frame], default, ref imageIndex);
        if (acquire == Result.ErrorOutOfDateKhr)
        {
            RecreateSwapchain();
            return;
        }
        if (acquire != Result.Success && acquire != Result.SuboptimalKhr)
        {
            throw new VulkanException("vkAcquireNextImageKHR", acquire);
        }

        vk.ResetFences(_ctx.Device, 1, in fence);

        var cmd = _commandBuffers[_frame];
        vk.ResetCommandBuffer(cmd, 0);
        Record(cmd, imageIndex, clearColor, record);

        var waitSemaphore = _imageAvailable[_frame];
        var signalSemaphore = _renderFinished[imageIndex];
        var waitStage = PipelineStageFlags.ColorAttachmentOutputBit;
        var submit = new SubmitInfo
        {
            SType = StructureType.SubmitInfo,
            WaitSemaphoreCount = 1,
            PWaitSemaphores = &waitSemaphore,
            PWaitDstStageMask = &waitStage,
            CommandBufferCount = 1,
            PCommandBuffers = &cmd,
            SignalSemaphoreCount = 1,
            PSignalSemaphores = &signalSemaphore,
        };
        VkCheck.Ok(vk.QueueSubmit(_ctx.GraphicsQueue, 1, in submit, fence), "vkQueueSubmit");

        var swapchain = Swapchain.Handle;
        var present = new PresentInfoKHR
        {
            SType = StructureType.PresentInfoKhr,
            WaitSemaphoreCount = 1,
            PWaitSemaphores = &signalSemaphore,
            SwapchainCount = 1,
            PSwapchains = &swapchain,
            PImageIndices = &imageIndex,
        };
        var presentResult = _ctx.KhrSwapchain.QueuePresent(_ctx.PresentQueue, in present);
        if (presentResult is Result.ErrorOutOfDateKhr or Result.SuboptimalKhr)
        {
            _needsRecreate = true;
        }
        else if (presentResult != Result.Success)
        {
            throw new VulkanException("vkQueuePresentKHR", presentResult);
        }

        _frame = (_frame + 1) % FramesInFlight;
    }

    /// <summary>Waits for the GPU, then destroys the swapchain, sync objects and command pool.</summary>
    public void Dispose()
    {
        var vk = _ctx.Vk;
        vk.DeviceWaitIdle(_ctx.Device);
        DestroyPerImageSemaphores();
        Swapchain.Dispose();
        for (var i = 0; i < FramesInFlight; i++)
        {
            vk.DestroySemaphore(_ctx.Device, _imageAvailable[i], null);
            vk.DestroyFence(_ctx.Device, _inFlight[i], null);
        }
        vk.DestroyCommandPool(_ctx.Device, _commandPool, null);
    }

    /// <summary>Records one frame: begin the render pass (clears the image), run the callback, end the pass.</summary>
    private void Record(CommandBuffer cmd, uint imageIndex, Color clearColor, Action<CommandBuffer, Swapchain>? record)
    {
        var vk = _ctx.Vk;
        var beginInfo = new CommandBufferBeginInfo { SType = StructureType.CommandBufferBeginInfo };
        VkCheck.Ok(vk.BeginCommandBuffer(cmd, in beginInfo), "vkBeginCommandBuffer");

        var clear = new ClearValue(new ClearColorValue(clearColor.R, clearColor.G, clearColor.B, clearColor.A));
        var passInfo = new RenderPassBeginInfo
        {
            SType = StructureType.RenderPassBeginInfo,
            RenderPass = Swapchain.RenderPass,
            Framebuffer = Swapchain.Framebuffers[imageIndex],
            RenderArea = new Rect2D(new Offset2D(0, 0), Swapchain.Extent),
            ClearValueCount = 1,
            PClearValues = &clear,
        };
        vk.CmdBeginRenderPass(cmd, in passInfo, SubpassContents.Inline);
        record?.Invoke(cmd, Swapchain);
        vk.CmdEndRenderPass(cmd);

        VkCheck.Ok(vk.EndCommandBuffer(cmd), "vkEndCommandBuffer");
    }

    /// <summary>Waits for the GPU, swaps in a new swapchain at the current size and recreates the per-image semaphores.</summary>
    private void RecreateSwapchain()
    {
        _needsRecreate = false;
        if (_width == 0 || _height == 0)
        {
            return;
        }

        _ctx.Vk.DeviceWaitIdle(_ctx.Device);
        var old = Swapchain;
        Swapchain = new Swapchain(_ctx, _width, _height, old);
        old.Dispose();
        DestroyPerImageSemaphores();
        CreatePerImageSemaphores();
    }

    /// <summary>Creates one "render finished" semaphore per swapchain image.</summary>
    private void CreatePerImageSemaphores()
    {
        var info = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
        _renderFinished = new Semaphore[Swapchain.Images.Length];
        for (var i = 0; i < _renderFinished.Length; i++)
        {
            VkCheck.Ok(_ctx.Vk.CreateSemaphore(_ctx.Device, in info, null, out _renderFinished[i]), "vkCreateSemaphore");
        }
    }

    /// <summary>Destroys the per-image "render finished" semaphores.</summary>
    private void DestroyPerImageSemaphores()
    {
        foreach (var s in _renderFinished)
        {
            _ctx.Vk.DestroySemaphore(_ctx.Device, s, null);
        }
        _renderFinished = [];
    }
}
