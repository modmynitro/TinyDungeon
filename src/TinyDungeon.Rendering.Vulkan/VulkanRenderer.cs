using Silk.NET.Vulkan;
using Silk.NET.Windowing;
using TinyDungeon.Core.Diagnostics;

namespace TinyDungeon.Rendering.Vulkan;

/// <summary>GLSL sources the renderer needs. The host provides them (from <c>assets/shaders</c>), so this project does not depend on the asset system.</summary>
/// <param name="SpriteVertex">Source of <c>sprite.vert</c>.</param>
/// <param name="SpriteFragment">Source of <c>sprite.frag</c>.</param>
public sealed record VulkanShaderSources(string SpriteVertex, string SpriteFragment);

/// <summary>Vulkan implementation of <see cref="IRenderer"/>.</summary>
/// <remarks>
/// Ties together <see cref="VulkanContext"/> (device), <see cref="FrameRenderer"/> (frame loop and swapchain)
/// and <see cref="ShaderCompiler"/>. For now it only clears the screen: drawing sprites and uploading
/// textures are not implemented yet (see the <c>TODO(sprites)</c> and <c>TODO(textures)</c> comments).
/// </remarks>
public sealed unsafe class VulkanRenderer : IRenderer
{
    private readonly VulkanContext _context;
    private readonly FrameRenderer _frames;
    private readonly ShaderModule _spriteVertex;
    private readonly ShaderModule _spriteFragment;
    private readonly Dictionary<int, (int Width, int Height)> _textures = [];
    private int _nextTextureId = 1;
    private bool _warnedSpritesTodo;

    /// <summary>Initialises Vulkan for the window and compiles the sprite shaders.</summary>
    /// <param name="view">A window created with Vulkan support, already initialised (e.g. inside its <c>Load</c> event).</param>
    /// <param name="shaders">GLSL sources to compile.</param>
    /// <param name="enableValidation">Turn on the Khronos validation layer if it is installed.</param>
    /// <exception cref="VulkanException">A Vulkan call failed.</exception>
    /// <exception cref="InvalidOperationException">A shader failed to compile.</exception>
    public VulkanRenderer(IView view, VulkanShaderSources shaders, bool enableValidation)
    {
        _context = new VulkanContext(view, enableValidation);
        ViewportWidth = view.FramebufferSize.X;
        ViewportHeight = view.FramebufferSize.Y;
        _frames = new FrameRenderer(_context, (uint)ViewportWidth, (uint)ViewportHeight);

        using (var compiler = new ShaderCompiler())
        {
            _spriteVertex = CreateShaderModule(compiler.CompileGlsl(shaders.SpriteVertex, ShaderStage.Vertex, "sprite.vert"));
            _spriteFragment = CreateShaderModule(compiler.CompileGlsl(shaders.SpriteFragment, ShaderStage.Fragment, "sprite.frag"));
        }

        // TODO(sprites): build the sprite pipeline:
        //   - descriptor set layout (combined image sampler, binding 0) + pipeline layout with a mat4 push constant
        //   - graphics pipeline using _spriteVertex/_spriteFragment, per-instance vertex input matching SpriteInstance,
        //     alpha blending, dynamic viewport/scissor, targeting _frames.Swapchain.RenderPass
        //   - per-frame host-visible instance buffer (FramesInFlight copies)
    }

    /// <inheritdoc />
    public int ViewportWidth { get; private set; }

    /// <inheritdoc />
    public int ViewportHeight { get; private set; }

    /// <inheritdoc />
    /// <remarks>Not implemented yet: hands out a handle but uploads nothing to the GPU.</remarks>
    public TextureHandle CreateTexture(int width, int height, ReadOnlySpan<byte> rgba)
    {
        // TODO(textures): create VkImage + memory, upload via staging buffer, create view + sampler + descriptor set.
        var handle = new TextureHandle(_nextTextureId++);
        _textures[handle.Id] = (width, height);
        return handle;
    }

    /// <inheritdoc />
    public void DestroyTexture(TextureHandle texture) => _textures.Remove(texture.Id);

    /// <inheritdoc />
    /// <remarks>The swapchain is rebuilt at the start of the next frame, not immediately.</remarks>
    public void Resize(int width, int height)
    {
        ViewportWidth = width;
        ViewportHeight = height;
        _frames.Resize((uint)Math.Max(0, width), (uint)Math.Max(0, height));
    }

    /// <inheritdoc />
    /// <remarks>Only clears the screen for now; <paramref name="sprites"/> are ignored (a warning is logged once).</remarks>
    public void Render(Camera2D camera, Color clearColor, ReadOnlySpan<SpriteInstance> sprites)
    {
        if (sprites.Length > 0 && !_warnedSpritesTodo)
        {
            Log.Warning($"VulkanRenderer: sprite pipeline not implemented yet; {sprites.Length} sprites ignored (clear only).");
            _warnedSpritesTodo = true;
        }

        // TODO(sprites): upload `sprites` into this frame's instance buffer and record draws in the callback:
        //   push camera.GetViewProjection(ViewportWidth, ViewportHeight), then one vkCmdDraw(6, count) per texture run.
        _frames.DrawFrame(clearColor, record: null);
    }

    /// <summary>Waits for the GPU, then frees all Vulkan resources, the device last.</summary>
    public void Dispose()
    {
        _context.Vk.DeviceWaitIdle(_context.Device);
        _context.Vk.DestroyShaderModule(_context.Device, _spriteVertex, null);
        _context.Vk.DestroyShaderModule(_context.Device, _spriteFragment, null);
        _frames.Dispose();
        _context.Dispose();
    }

    /// <summary>Wraps SPIR-V bytecode in a <see cref="ShaderModule"/>.</summary>
    private ShaderModule CreateShaderModule(byte[] spirv)
    {
        fixed (byte* code = spirv)
        {
            var info = new ShaderModuleCreateInfo
            {
                SType = StructureType.ShaderModuleCreateInfo,
                CodeSize = (nuint)spirv.Length,
                PCode = (uint*)code,
            };
            VkCheck.Ok(_context.Vk.CreateShaderModule(_context.Device, in info, null, out var module), "vkCreateShaderModule");
            return module;
        }
    }
}
