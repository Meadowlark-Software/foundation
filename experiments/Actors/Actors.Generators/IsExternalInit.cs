#pragma warning disable IDE0130 // The compiler looks the type up in this namespace only.
namespace System.Runtime.CompilerServices;
#pragma warning restore IDE0130

/// <summary>Lets records with <c>init</c> properties compile for .NET Standard 2.0, which lacks the type.</summary>
/// <remarks>Static: the compiler only looks the type up by name.</remarks>
internal static class IsExternalInit;
