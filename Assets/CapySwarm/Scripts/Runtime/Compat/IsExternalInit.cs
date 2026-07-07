// Polyfill required to use C# 9 `init`-only property setters under Unity's target framework
// (.NET Standard 2.1 / .NET Framework compat), which doesn't ship this marker type — it was
// introduced in .NET 5. The Roslyn compiler only checks for the type's existence by name; an
// empty internal placeholder is sufficient. One copy per assembly that uses `init` accessors.
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit
    {
    }
}
