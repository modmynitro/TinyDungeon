using System.Text;
using Silk.NET.Shaderc;
using TinyDungeon.Core.Diagnostics;

namespace TinyDungeon.Rendering.Vulkan;

/// <summary>Pipeline stage a shader is compiled for.</summary>
public enum ShaderStage
{
    /// <summary>Vertex shader (<c>.vert</c>).</summary>
    Vertex,

    /// <summary>Fragment shader (<c>.frag</c>).</summary>
    Fragment,
}

/// <summary>Compiles GLSL to SPIR-V at runtime with shaderc, so no external <c>glslc</c> is needed.</summary>
/// <remarks>
/// Targets Vulkan 1.3. Owns native shaderc objects, so dispose it when done. A single instance is not thread-safe.
/// </remarks>
public sealed unsafe class ShaderCompiler : IDisposable
{
    private readonly Shaderc _shaderc;
    private readonly Compiler* _compiler;
    private readonly CompileOptions* _options;

    /// <summary>Creates a compiler.</summary>
    /// <param name="optimize">Optimise the output for performance. Turn off to keep debug-friendly SPIR-V.</param>
    public ShaderCompiler(bool optimize = true)
    {
        _shaderc = Shaderc.GetApi();
        _compiler = _shaderc.CompilerInitialize();
        _options = _shaderc.CompileOptionsInitialize();
        _shaderc.CompileOptionsSetTargetEnv(_options, TargetEnv.Vulkan, (uint)EnvVersion.Vulkan13);
        if (optimize)
        {
            _shaderc.CompileOptionsSetOptimizationLevel(_options, OptimizationLevel.Performance);
        }
    }

    /// <summary>Compiles one GLSL shader.</summary>
    /// <param name="source">GLSL source code; must have <c>main</c> as its entry point.</param>
    /// <param name="stage">Stage to compile for.</param>
    /// <param name="fileName">Name used in error messages.</param>
    /// <returns>SPIR-V bytecode, ready for <c>vkCreateShaderModule</c>.</returns>
    /// <exception cref="InvalidOperationException">Compilation failed; the message contains the compiler output.</exception>
    public byte[] CompileGlsl(string source, ShaderStage stage, string fileName)
    {
        var kind = stage switch
        {
            ShaderStage.Vertex => ShaderKind.GlslVertexShader,
            ShaderStage.Fragment => ShaderKind.GlslFragmentShader,
            _ => throw new ArgumentOutOfRangeException(nameof(stage)),
        };

        var sourceBytes = Encoding.UTF8.GetBytes(source);
        var result = _shaderc.CompileIntoSpv(_compiler, source, (nuint)sourceBytes.Length, kind, fileName, "main", _options);
        try
        {
            var status = _shaderc.ResultGetCompilationStatus(result);
            if (status != CompilationStatus.Success)
            {
                throw new InvalidOperationException($"Shader '{fileName}' failed to compile ({status}):\n{_shaderc.ResultGetErrorMessageS(result)}");
            }

            var length = (int)_shaderc.ResultGetLength(result);
            var spirv = new ReadOnlySpan<byte>(_shaderc.ResultGetBytes(result), length).ToArray();
            Log.Debug($"Compiled shader '{fileName}' ({length} bytes SPIR-V)");
            return spirv;
        }
        finally
        {
            _shaderc.ResultRelease(result);
        }
    }

    /// <summary>Releases the native compiler and options.</summary>
    public void Dispose()
    {
        _shaderc.CompileOptionsRelease(_options);
        _shaderc.CompilerRelease(_compiler);
        _shaderc.Dispose();
    }
}
