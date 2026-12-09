using System.Runtime.InteropServices;
using Silk.NET.Core;
using Silk.NET.Core.Contexts;
using Silk.NET.Core.Native;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.EXT;
using Silk.NET.Vulkan.Extensions.KHR;
using Silk.NET.Windowing;
using TinyDungeon.Core.Diagnostics;

namespace TinyDungeon.Rendering.Vulkan;

/// <summary>
/// Owns the Vulkan objects that live as long as the window: instance, surface, GPU, logical device and queues.
/// </summary>
/// <remarks>
/// Created once at startup. Objects that depend on the window size live in <see cref="Swapchain"/>
/// and are rebuilt on resize. Requests Vulkan 1.3 and only the swapchain device extension.
/// </remarks>
public sealed unsafe class VulkanContext : IDisposable
{
    private const string ValidationLayer = "VK_LAYER_KHRONOS_validation";

    private readonly ExtDebugUtils? _debugUtils;
    private readonly DebugUtilsMessengerEXT _debugMessenger;

    /// <summary>Initialises Vulkan for the given window.</summary>
    /// <param name="view">A window created with Vulkan support (e.g. from <c>WindowOptions.DefaultVulkan</c>), already initialised.</param>
    /// <param name="enableValidation">
    /// Turn on <c>VK_LAYER_KHRONOS_validation</c> and send its messages to <see cref="TinyDungeon.Core.Diagnostics.Log"/>.
    /// A warning is logged, and startup continues, if the layer is not installed.
    /// </param>
    /// <exception cref="PlatformNotSupportedException">The window has no Vulkan surface.</exception>
    /// <exception cref="NotSupportedException">No suitable GPU or a required extension is missing.</exception>
    /// <exception cref="VulkanException">A Vulkan call failed.</exception>
    public VulkanContext(IView view, bool enableValidation)
    {
        if (view.VkSurface is null)
        {
            throw new PlatformNotSupportedException("The window was not created with Vulkan support.");
        }

        Vk = Vk.GetApi();

        var validation = enableValidation && IsLayerAvailable(ValidationLayer);
        if (enableValidation && !validation)
        {
            Log.Warning($"{ValidationLayer} not installed; continuing without validation.");
        }

        Instance = CreateInstance(view.VkSurface, validation);

        if (validation && Vk.TryGetInstanceExtension(Instance, out ExtDebugUtils debugUtils))
        {
            _debugUtils = debugUtils;
            _debugMessenger = CreateDebugMessenger(debugUtils);
        }

        if (!Vk.TryGetInstanceExtension(Instance, out KhrSurface khrSurface))
        {
            throw new NotSupportedException("VK_KHR_surface is not available.");
        }
        KhrSurface = khrSurface;
        Surface = view.VkSurface.Create<AllocationCallbacks>(Instance.ToHandle(), null).ToSurface();

        (PhysicalDevice, GraphicsQueueFamily, PresentQueueFamily) = PickPhysicalDevice();
        Device = CreateDevice(validation);

        Vk.GetDeviceQueue(Device, GraphicsQueueFamily, 0, out var graphicsQueue);
        Vk.GetDeviceQueue(Device, PresentQueueFamily, 0, out var presentQueue);
        GraphicsQueue = graphicsQueue;
        PresentQueue = presentQueue;

        if (!Vk.TryGetDeviceExtension(Instance, Device, out KhrSwapchain khrSwapchain))
        {
            throw new NotSupportedException("VK_KHR_swapchain is not available.");
        }
        KhrSwapchain = khrSwapchain;
    }

    /// <summary>Silk.NET entry point for core Vulkan functions.</summary>
    public Vk Vk { get; }

    /// <summary>The Vulkan instance.</summary>
    public Instance Instance { get; }

    /// <summary>Functions of the <c>VK_KHR_surface</c> instance extension.</summary>
    public KhrSurface KhrSurface { get; }

    /// <summary>Functions of the <c>VK_KHR_swapchain</c> device extension.</summary>
    public KhrSwapchain KhrSwapchain { get; }

    /// <summary>Presentation surface of the window.</summary>
    public SurfaceKHR Surface { get; }

    /// <summary>The selected GPU. Discrete GPUs are preferred over integrated ones.</summary>
    public PhysicalDevice PhysicalDevice { get; }

    /// <summary>Logical device created on <see cref="PhysicalDevice"/>.</summary>
    public Device Device { get; }

    /// <summary>Index of the queue family used for graphics commands.</summary>
    public uint GraphicsQueueFamily { get; }

    /// <summary>Index of the queue family that can present to <see cref="Surface"/>. Often the same as <see cref="GraphicsQueueFamily"/>.</summary>
    public uint PresentQueueFamily { get; }

    /// <summary>Queue that command buffers are submitted to.</summary>
    public Queue GraphicsQueue { get; }

    /// <summary>Queue used to present swapchain images.</summary>
    public Queue PresentQueue { get; }

    /// <summary>Waits for the GPU to finish, then destroys the device, surface, debug messenger and instance.</summary>
    /// <remarks>Dispose everything created from this context (swapchains, frame renderers, ...) first.</remarks>
    public void Dispose()
    {
        Vk.DeviceWaitIdle(Device);
        Vk.DestroyDevice(Device, null);
        KhrSurface.DestroySurface(Instance, Surface, null);
        _debugUtils?.DestroyDebugUtilsMessenger(Instance, _debugMessenger, null);
        Vk.DestroyInstance(Instance, null);
        Vk.Dispose();
    }

    /// <summary>Returns whether the instance layer <paramref name="name"/> is installed.</summary>
    private bool IsLayerAvailable(string name)
    {
        uint count = 0;
        Vk.EnumerateInstanceLayerProperties(ref count, null);
        var layers = new LayerProperties[count];
        fixed (LayerProperties* p = layers)
        {
            Vk.EnumerateInstanceLayerProperties(ref count, p);
        }
        foreach (var layer in layers)
        {
            if (Marshal.PtrToStringAnsi((nint)layer.LayerName) == name)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Creates the instance with the extensions the window needs (plus debug utils when validating).</summary>
    private Instance CreateInstance(IVkSurface surface, bool validation)
    {
        var appName = (byte*)SilkMarshal.StringToPtr("TinyDungeon");
        var engineName = (byte*)SilkMarshal.StringToPtr("TinyDungeon");

        var windowExtensions = surface.GetRequiredExtensions(out var windowExtensionCount);
        var extensions = new List<string>();
        for (var i = 0; i < windowExtensionCount; i++)
        {
            extensions.Add(SilkMarshal.PtrToString((nint)windowExtensions[i])!);
        }
        if (validation)
        {
            extensions.Add(ExtDebugUtils.ExtensionName);
        }

        var extensionPtrs = (byte**)SilkMarshal.StringArrayToPtr(extensions);
        var layerPtrs = validation ? (byte**)SilkMarshal.StringArrayToPtr([ValidationLayer]) : null;

        try
        {
            var appInfo = new ApplicationInfo
            {
                SType = StructureType.ApplicationInfo,
                PApplicationName = appName,
                ApplicationVersion = new Version32(0, 1, 0),
                PEngineName = engineName,
                EngineVersion = new Version32(0, 1, 0),
                ApiVersion = Vk.Version13,
            };
            var createInfo = new InstanceCreateInfo
            {
                SType = StructureType.InstanceCreateInfo,
                PApplicationInfo = &appInfo,
                EnabledExtensionCount = (uint)extensions.Count,
                PpEnabledExtensionNames = extensionPtrs,
                EnabledLayerCount = validation ? 1u : 0u,
                PpEnabledLayerNames = layerPtrs,
            };

            VkCheck.Ok(Vk.CreateInstance(in createInfo, null, out var instance), "vkCreateInstance");
            Log.Info($"Vulkan instance created (extensions: {string.Join(", ", extensions)})");
            return instance;
        }
        finally
        {
            SilkMarshal.Free((nint)appName);
            SilkMarshal.Free((nint)engineName);
            SilkMarshal.Free((nint)extensionPtrs);
            if (layerPtrs is not null)
            {
                SilkMarshal.Free((nint)layerPtrs);
            }
        }
    }

    /// <summary>Sends validation warnings and errors to <see cref="OnDebugMessage"/>.</summary>
    private DebugUtilsMessengerEXT CreateDebugMessenger(ExtDebugUtils debugUtils)
    {
        var createInfo = new DebugUtilsMessengerCreateInfoEXT
        {
            SType = StructureType.DebugUtilsMessengerCreateInfoExt,
            MessageSeverity = DebugUtilsMessageSeverityFlagsEXT.WarningBitExt | DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt,
            MessageType = DebugUtilsMessageTypeFlagsEXT.GeneralBitExt
                          | DebugUtilsMessageTypeFlagsEXT.ValidationBitExt
                          | DebugUtilsMessageTypeFlagsEXT.PerformanceBitExt,
            PfnUserCallback = (DebugUtilsMessengerCallbackFunctionEXT)OnDebugMessage,
        };
        VkCheck.Ok(debugUtils.CreateDebugUtilsMessenger(Instance, in createInfo, null, out var messenger), "vkCreateDebugUtilsMessengerEXT");
        return messenger;
    }

    /// <summary>Validation-layer callback; writes each message to <see cref="TinyDungeon.Core.Diagnostics.Log"/>.</summary>
    /// <returns>Always <see cref="Vk.False"/>, as the spec requires (the call that triggered it is not aborted).</returns>
    private static uint OnDebugMessage(
        DebugUtilsMessageSeverityFlagsEXT severity,
        DebugUtilsMessageTypeFlagsEXT type,
        DebugUtilsMessengerCallbackDataEXT* data,
        void* userData)
    {
        var message = $"[Vulkan] {Marshal.PtrToStringAnsi((nint)data->PMessage)}";
        if (severity.HasFlag(DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt))
        {
            Log.Error(message);
        }
        else
        {
            Log.Warning(message);
        }
        return Vk.False;
    }

    /// <summary>
    /// Picks a GPU that supports swapchains and has queues for graphics and presentation.
    /// Discrete GPUs score highest, then integrated, then virtual, then any other kind.
    /// </summary>
    private (PhysicalDevice Device, uint Graphics, uint Present) PickPhysicalDevice()
    {
        var devices = Vk.GetPhysicalDevices(Instance);
        (PhysicalDevice, uint, uint)? best = null;
        var bestScore = -1;

        foreach (var device in devices)
        {
            if (!SupportsSwapchain(device) || FindQueueFamilies(device) is not { } families)
            {
                continue;
            }

            Vk.GetPhysicalDeviceProperties(device, out var props);
            var score = props.DeviceType switch
            {
                PhysicalDeviceType.DiscreteGpu => 3,
                PhysicalDeviceType.IntegratedGpu => 2,
                PhysicalDeviceType.VirtualGpu => 1,
                _ => 0,
            };
            if (score > bestScore)
            {
                bestScore = score;
                best = (device, families.Graphics, families.Present);
            }
        }

        if (best is not { } chosen)
        {
            throw new NotSupportedException("No Vulkan device with graphics + present + swapchain support found.");
        }

        Vk.GetPhysicalDeviceProperties(chosen.Item1, out var chosenProps);
        Log.Info($"Using GPU: {Marshal.PtrToStringAnsi((nint)chosenProps.DeviceName)} ({chosenProps.DeviceType})");
        return chosen;
    }

    /// <summary>Returns whether <paramref name="device"/> supports <c>VK_KHR_swapchain</c>.</summary>
    private bool SupportsSwapchain(PhysicalDevice device)
    {
        uint count = 0;
        Vk.EnumerateDeviceExtensionProperties(device, (byte*)null, ref count, null);
        var props = new ExtensionProperties[count];
        fixed (ExtensionProperties* p = props)
        {
            Vk.EnumerateDeviceExtensionProperties(device, (byte*)null, ref count, p);
        }
        foreach (var ext in props)
        {
            if (Marshal.PtrToStringAnsi((nint)ext.ExtensionName) == KhrSwapchain.ExtensionName)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Finds the first queue family that supports graphics and the first that can present to the surface.</summary>
    /// <returns>The two family indices, or <see langword="null"/> if either is missing.</returns>
    private (uint Graphics, uint Present)? FindQueueFamilies(PhysicalDevice device)
    {
        uint count = 0;
        Vk.GetPhysicalDeviceQueueFamilyProperties(device, ref count, null);
        var families = new QueueFamilyProperties[count];
        fixed (QueueFamilyProperties* p = families)
        {
            Vk.GetPhysicalDeviceQueueFamilyProperties(device, ref count, p);
        }

        uint? graphics = null;
        uint? present = null;
        for (uint i = 0; i < count; i++)
        {
            if (families[i].QueueFlags.HasFlag(QueueFlags.GraphicsBit))
            {
                graphics ??= i;
            }
            KhrSurface.GetPhysicalDeviceSurfaceSupport(device, i, Surface, out var supported);
            if (supported)
            {
                present ??= i;
            }
            if (graphics is not null && present is not null)
            {
                return (graphics.Value, present.Value);
            }
        }
        return null;
    }

    /// <summary>Creates the logical device with one queue per distinct queue family.</summary>
    /// <remarks>Device layers are deprecated, but are still set for compatibility with older drivers.</remarks>
    private Device CreateDevice(bool validation)
    {
        var uniqueFamilies = new HashSet<uint> { GraphicsQueueFamily, PresentQueueFamily }.ToArray();
        var queueInfos = stackalloc DeviceQueueCreateInfo[uniqueFamilies.Length];
        var priority = 1f;
        for (var i = 0; i < uniqueFamilies.Length; i++)
        {
            queueInfos[i] = new DeviceQueueCreateInfo
            {
                SType = StructureType.DeviceQueueCreateInfo,
                QueueFamilyIndex = uniqueFamilies[i],
                QueueCount = 1,
                PQueuePriorities = &priority,
            };
        }

        var features = new PhysicalDeviceFeatures();
        var extensionPtrs = (byte**)SilkMarshal.StringArrayToPtr([KhrSwapchain.ExtensionName]);
        var layerPtrs = validation ? (byte**)SilkMarshal.StringArrayToPtr([ValidationLayer]) : null;
        try
        {
            var createInfo = new DeviceCreateInfo
            {
                SType = StructureType.DeviceCreateInfo,
                QueueCreateInfoCount = (uint)uniqueFamilies.Length,
                PQueueCreateInfos = queueInfos,
                PEnabledFeatures = &features,
                EnabledExtensionCount = 1,
                PpEnabledExtensionNames = extensionPtrs,
                EnabledLayerCount = validation ? 1u : 0u,
                PpEnabledLayerNames = layerPtrs,
            };
            VkCheck.Ok(Vk.CreateDevice(PhysicalDevice, in createInfo, null, out var device), "vkCreateDevice");
            return device;
        }
        finally
        {
            SilkMarshal.Free((nint)extensionPtrs);
            if (layerPtrs is not null)
            {
                SilkMarshal.Free((nint)layerPtrs);
            }
        }
    }
}
