using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;

namespace TinyDungeon.Rendering.Vulkan;

/// <summary>
/// The swapchain plus everything that depends on its size and format: image views, the render pass
/// and one framebuffer per image.
/// </summary>
/// <remarks>
/// Immutable: when the window is resized or the surface goes out of date, <see cref="FrameRenderer"/>
/// creates a new instance and disposes this one. Prefers <c>B8G8R8A8_SRGB</c> and uses FIFO presentation (vsync).
/// </remarks>
public sealed unsafe class Swapchain : IDisposable
{
    private readonly VulkanContext _ctx;

    /// <summary>Creates a swapchain for the context's surface.</summary>
    /// <param name="ctx">Device and surface to use.</param>
    /// <param name="width">Desired width in pixels. Ignored if the surface dictates its own size.</param>
    /// <param name="height">Desired height in pixels. Ignored if the surface dictates its own size.</param>
    /// <param name="old">
    /// The swapchain being replaced, if any. Passing it lets the driver reuse resources;
    /// the caller must still dispose it afterwards.
    /// </param>
    /// <exception cref="VulkanException">A Vulkan call failed.</exception>
    public Swapchain(VulkanContext ctx, uint width, uint height, Swapchain? old = null)
    {
        _ctx = ctx;
        var vk = ctx.Vk;

        ctx.KhrSurface.GetPhysicalDeviceSurfaceCapabilities(ctx.PhysicalDevice, ctx.Surface, out var caps);
        var format = ChooseFormat();
        Format = format.Format;
        Extent = ChooseExtent(caps, width, height);

        var imageCount = caps.MinImageCount + 1;
        if (caps.MaxImageCount > 0 && imageCount > caps.MaxImageCount)
        {
            imageCount = caps.MaxImageCount;
        }

        var families = stackalloc uint[] { ctx.GraphicsQueueFamily, ctx.PresentQueueFamily };
        var concurrent = ctx.GraphicsQueueFamily != ctx.PresentQueueFamily;

        var createInfo = new SwapchainCreateInfoKHR
        {
            SType = StructureType.SwapchainCreateInfoKhr,
            Surface = ctx.Surface,
            MinImageCount = imageCount,
            ImageFormat = format.Format,
            ImageColorSpace = format.ColorSpace,
            ImageExtent = Extent,
            ImageArrayLayers = 1,
            ImageUsage = ImageUsageFlags.ColorAttachmentBit,
            ImageSharingMode = concurrent ? SharingMode.Concurrent : SharingMode.Exclusive,
            QueueFamilyIndexCount = concurrent ? 2u : 0u,
            PQueueFamilyIndices = concurrent ? families : null,
            PreTransform = caps.CurrentTransform,
            CompositeAlpha = CompositeAlphaFlagsKHR.OpaqueBitKhr,
            PresentMode = PresentModeKHR.FifoKhr, // always available, vsync
            Clipped = true,
            OldSwapchain = old?.Handle ?? default,
        };
        VkCheck.Ok(ctx.KhrSwapchain.CreateSwapchain(ctx.Device, in createInfo, null, out var handle), "vkCreateSwapchainKHR");
        Handle = handle;

        uint count = 0;
        ctx.KhrSwapchain.GetSwapchainImages(ctx.Device, Handle, ref count, null);
        Images = new Image[count];
        fixed (Image* p = Images)
        {
            ctx.KhrSwapchain.GetSwapchainImages(ctx.Device, Handle, ref count, p);
        }

        ImageViews = new ImageView[count];
        for (var i = 0; i < count; i++)
        {
            var viewInfo = new ImageViewCreateInfo
            {
                SType = StructureType.ImageViewCreateInfo,
                Image = Images[i],
                ViewType = ImageViewType.Type2D,
                Format = Format,
                SubresourceRange = new ImageSubresourceRange(ImageAspectFlags.ColorBit, 0, 1, 0, 1),
            };
            VkCheck.Ok(vk.CreateImageView(ctx.Device, in viewInfo, null, out ImageViews[i]), "vkCreateImageView");
        }

        RenderPass = CreateRenderPass();

        Framebuffers = new Framebuffer[count];
        for (var i = 0; i < count; i++)
        {
            var attachment = ImageViews[i];
            var fbInfo = new FramebufferCreateInfo
            {
                SType = StructureType.FramebufferCreateInfo,
                RenderPass = RenderPass,
                AttachmentCount = 1,
                PAttachments = &attachment,
                Width = Extent.Width,
                Height = Extent.Height,
                Layers = 1,
            };
            VkCheck.Ok(vk.CreateFramebuffer(ctx.Device, in fbInfo, null, out Framebuffers[i]), "vkCreateFramebuffer");
        }
    }

    /// <summary>The Vulkan swapchain handle.</summary>
    public SwapchainKHR Handle { get; }

    /// <summary>Pixel format of the swapchain images.</summary>
    public Format Format { get; }

    /// <summary>Size of the swapchain images in pixels.</summary>
    public Extent2D Extent { get; }

    /// <summary>Swapchain images. Owned by the swapchain; never destroy them directly.</summary>
    public Image[] Images { get; }

    /// <summary>One view per entry in <see cref="Images"/>.</summary>
    public ImageView[] ImageViews { get; }

    /// <summary>
    /// Single-subpass render pass that clears the image when the pass begins and leaves it ready
    /// to present. Pipelines that draw into the swapchain must be compatible with it.
    /// </summary>
    public RenderPass RenderPass { get; }

    /// <summary>One framebuffer per swapchain image; index with the image index from <c>vkAcquireNextImageKHR</c>.</summary>
    public Framebuffer[] Framebuffers { get; }

    /// <summary>Destroys the framebuffers, render pass, image views and the swapchain.</summary>
    /// <remarks>The GPU must no longer be using any of them; call <c>vkDeviceWaitIdle</c> first.</remarks>
    public void Dispose()
    {
        var vk = _ctx.Vk;
        foreach (var fb in Framebuffers)
        {
            vk.DestroyFramebuffer(_ctx.Device, fb, null);
        }
        vk.DestroyRenderPass(_ctx.Device, RenderPass, null);
        foreach (var view in ImageViews)
        {
            vk.DestroyImageView(_ctx.Device, view, null);
        }
        _ctx.KhrSwapchain.DestroySwapchain(_ctx.Device, Handle, null);
    }

    /// <summary>Picks <c>B8G8R8A8_SRGB</c> with the sRGB non-linear color space if available, otherwise the first format reported.</summary>
    private SurfaceFormatKHR ChooseFormat()
    {
        uint count = 0;
        _ctx.KhrSurface.GetPhysicalDeviceSurfaceFormats(_ctx.PhysicalDevice, _ctx.Surface, ref count, null);
        var formats = new SurfaceFormatKHR[count];
        fixed (SurfaceFormatKHR* p = formats)
        {
            _ctx.KhrSurface.GetPhysicalDeviceSurfaceFormats(_ctx.PhysicalDevice, _ctx.Surface, ref count, p);
        }

        foreach (var f in formats)
        {
            if (f.Format == Format.B8G8R8A8Srgb && f.ColorSpace == ColorSpaceKHR.SpaceSrgbNonlinearKhr)
            {
                return f;
            }
        }
        return formats[0];
    }

    /// <summary>
    /// Uses the surface's current size; if the surface reports the special value <c>uint.MaxValue</c>
    /// (the application chooses), clamps the requested size to the allowed range.
    /// </summary>
    private static Extent2D ChooseExtent(SurfaceCapabilitiesKHR caps, uint width, uint height)
    {
        if (caps.CurrentExtent.Width != uint.MaxValue)
        {
            return caps.CurrentExtent;
        }
        return new Extent2D(
            Math.Clamp(width, caps.MinImageExtent.Width, caps.MaxImageExtent.Width),
            Math.Clamp(height, caps.MinImageExtent.Height, caps.MaxImageExtent.Height));
    }

    /// <summary>Creates the render pass described by <see cref="RenderPass"/>.</summary>
    private RenderPass CreateRenderPass()
    {
        var color = new AttachmentDescription
        {
            Format = Format,
            Samples = SampleCountFlags.Count1Bit,
            LoadOp = AttachmentLoadOp.Clear,
            StoreOp = AttachmentStoreOp.Store,
            StencilLoadOp = AttachmentLoadOp.DontCare,
            StencilStoreOp = AttachmentStoreOp.DontCare,
            InitialLayout = ImageLayout.Undefined,
            FinalLayout = ImageLayout.PresentSrcKhr,
        };
        var colorRef = new AttachmentReference(0, ImageLayout.ColorAttachmentOptimal);
        var subpass = new SubpassDescription
        {
            PipelineBindPoint = PipelineBindPoint.Graphics,
            ColorAttachmentCount = 1,
            PColorAttachments = &colorRef,
        };
        var dependency = new SubpassDependency
        {
            SrcSubpass = Vk.SubpassExternal,
            DstSubpass = 0,
            SrcStageMask = PipelineStageFlags.ColorAttachmentOutputBit,
            DstStageMask = PipelineStageFlags.ColorAttachmentOutputBit,
            DstAccessMask = AccessFlags.ColorAttachmentWriteBit,
        };
        var info = new RenderPassCreateInfo
        {
            SType = StructureType.RenderPassCreateInfo,
            AttachmentCount = 1,
            PAttachments = &color,
            SubpassCount = 1,
            PSubpasses = &subpass,
            DependencyCount = 1,
            PDependencies = &dependency,
        };
        VkCheck.Ok(_ctx.Vk.CreateRenderPass(_ctx.Device, in info, null, out var renderPass), "vkCreateRenderPass");
        return renderPass;
    }
}
