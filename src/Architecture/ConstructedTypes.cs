using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Finds the types another type's code constructs, by reading its compiled instructions.</summary>
internal static class ConstructedTypes
{
    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<short, OpCode> Instructions = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => field.GetValue(null))
        .OfType<OpCode>()
        .ToDictionary(instruction => instruction.Value);

    /// <summary>
    /// The types <paramref name="type"/> constructs with <c>new</c> in its members, their lambdas, local functions and
    /// asynchronous bodies.
    /// </summary>
    /// <remarks>The compiler puts those bodies in nested types of its own. A nested type a person wrote is another type.</remarks>
    public static IReadOnlySet<Type> By(Type type) =>
        WithCompiledParts(type)
            .SelectMany(part => part.GetMethods(Declared).Concat<MethodBase>(part.GetConstructors(Declared)))
            .SelectMany(Constructed)
            .ToHashSet();

    private static IEnumerable<Type> WithCompiledParts(Type type) =>
        type.GetNestedTypes(Declared)
            .Where(nested => nested.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            .SelectMany(WithCompiledParts)
            .Prepend(type);

    private static IEnumerable<Type> Constructed(MethodBase method)
    {
        if (method.GetMethodBody()?.GetILAsByteArray() is not { } code)
        {
            yield break;
        }

        var typeArguments = method.DeclaringType?.GetGenericArguments();
        var methodArguments = method.IsGenericMethodDefinition ? method.GetGenericArguments() : null;

        for (var position = 0; position < code.Length;)
        {
            var instruction = InstructionAt(code, position);
            position += instruction.Size;

            if (instruction == OpCodes.Newobj
                && method.Module.ResolveMethod(BitConverter.ToInt32(code, position), typeArguments, methodArguments)?.DeclaringType is { } constructed)
            {
                yield return constructed;
            }

            position += OperandSize(instruction, code, position);
        }
    }

    // A two-byte instruction starts with 0xFE, which no one-byte instruction uses.
    private static OpCode InstructionAt(byte[] code, int position) =>
        Instructions[code[position] == 0xFE ? (short)((code[position] << 8) | code[position + 1]) : code[position]];

    private static int OperandSize(OpCode instruction, byte[] code, int position) => instruction.OperandType switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(code, position)),
        _ => 4,
    };
}
