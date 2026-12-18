using JasperFx;
using JasperFx.CodeGeneration;
using Wolverine;

namespace SoftHouse.Hosting.Messaging;

/// <summary>
/// How a host gets its Wolverine handler code - decided by how it was built, not by the environment it runs in.
/// A host built with <c>-p:WolverineStaticCode=true</c> (every container image) ran <c>codegen write</c> as a step
/// of its build (Directory.Build.targets) and carries no Roslyn: it loads the generated code by name and refuses to
/// start when a handler's code is missing. Anything else (<c>dotnet run</c>, the tests) compiles the code with
/// Roslyn on first use.
/// </summary>
public static class WolverineCodegen
{
    private static bool InImage { get; } =
#if WOLVERINE_STATIC_CODE
        true;
#else
        false;
#endif

    /// <summary>The JasperFx command the image build runs: <c>codegen write</c> (or <c>codegen preview</c>).</summary>
    public static bool IsCommand(string[] args) => args is ["codegen", ..];

    public static void UseStaticCodeInImage(this WolverineOptions options) =>
        options.Services.CritterStackDefaults(defaults =>
        {
            foreach (var profile in new[] { defaults.Development, defaults.Production })
            {
                profile.GeneratedCodeMode = InImage ? TypeLoadMode.Static : TypeLoadMode.Dynamic;
                profile.AssertAllPreGeneratedTypesExist = InImage;
            }
        });
}
