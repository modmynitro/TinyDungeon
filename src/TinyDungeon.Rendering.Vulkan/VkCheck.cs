using Silk.NET.Vulkan;

namespace TinyDungeon.Rendering.Vulkan;

/// <summary>Helpers for checking <see cref="Result"/> codes returned by Vulkan calls.</summary>
internal static class VkCheck
{
    /// <summary>Throws <see cref="VulkanException"/> unless <paramref name="result"/> is <see cref="Result.Success"/>.</summary>
    /// <param name="result">Value returned by the Vulkan call.</param>
    /// <param name="call">Name of the Vulkan function, used in the exception message.</param>
    public static void Ok(Result result, string call)
    {
        if (result != Result.Success)
        {
            throw new VulkanException(call, result);
        }
    }
}

/// <summary>Thrown when a Vulkan call returns an error code.</summary>
/// <param name="call">Name of the Vulkan function that failed, e.g. <c>vkCreateDevice</c>.</param>
/// <param name="result">The error code it returned.</param>
public sealed class VulkanException(string call, Result result)
    : Exception($"{call} failed: {result}")
{
    /// <summary>The Vulkan error code.</summary>
    public Result Result { get; } = result;
}
