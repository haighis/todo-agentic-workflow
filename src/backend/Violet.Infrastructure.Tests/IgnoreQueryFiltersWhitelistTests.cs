using System.Reflection;
using System.Reflection.Emit;
using FluentAssertions;
using Violet.Infrastructure.Persistence;
using Xunit;

namespace Violet.Infrastructure.Tests;

/// <summary>
/// Architectural guardrail for ADR-006 §EF Core enforcement / plan-006 T22:
/// only a small, reviewable set of methods may call
/// <c>EntityFrameworkQueryableExtensions.IgnoreQueryFilters&lt;T&gt;</c>. Every
/// other bypass is a multi-tenancy hole.
/// </summary>
/// <remarks>
/// Walks every method body in the production assemblies using
/// <see cref="MethodBase.GetMethodBody"/> + <see cref="OpCodes"/>. Every
/// <c>call</c> / <c>callvirt</c> whose metadata token resolves to
/// <c>IgnoreQueryFilters</c> (either overload) is logged as
/// <c>"FullyQualifiedType.Method"</c> and compared against
/// <see cref="IgnoreQueryFiltersWhitelist.AllowedCallers"/>. Overloads
/// collapse to the same entry because the key is method name, not signature.
/// </remarks>
public class IgnoreQueryFiltersWhitelistTests
{
    private static readonly string[] AssembliesToScan =
    {
        "Violet.Api",
        "Violet.Application",
        "Violet.Infrastructure",
    };

    private static readonly Dictionary<short, OpCode> OpCodeTable = BuildOpCodeTable();

    [Fact]
    public void OnlyWhitelistedCallersMayBypassQueryFilter()
    {
        var violations = new List<string>();

        foreach (var assemblyName in AssembliesToScan)
        {
            var assembly = LoadProductionAssembly(assemblyName);
            foreach (var caller in ScanForIgnoreQueryFilterCallers(assembly))
            {
                if (!IgnoreQueryFiltersWhitelist.AllowedCallers.Contains(caller))
                {
                    violations.Add(caller);
                }
            }
        }

        violations.Should().BeEmpty(
            "every IgnoreQueryFilters call must be registered in IgnoreQueryFiltersWhitelist. "
            + "Unexpected callers: {0}",
            string.Join(", ", violations));
    }

    private static Assembly LoadProductionAssembly(string assemblyName)
    {
        // The test assembly's output directory already carries every referenced
        // assembly's dll; loading by name off AssemblyName reuses an existing
        // instance if it's already pulled in.
        return Assembly.Load(new AssemblyName(assemblyName));
    }

    private static IEnumerable<string> ScanForIgnoreQueryFilterCallers(Assembly assembly)
    {
        foreach (var type in SafeGetTypes(assembly))
        {
            const BindingFlags AllMethods =
                BindingFlags.Public | BindingFlags.NonPublic
                | BindingFlags.Static | BindingFlags.Instance
                | BindingFlags.DeclaredOnly;

            foreach (var method in type.GetMethods(AllMethods))
            {
                foreach (var caller in ScanMethod(method))
                {
                    yield return caller;
                }
            }
            foreach (var ctor in type.GetConstructors(AllMethods))
            {
                foreach (var caller in ScanMethod(ctor))
                {
                    yield return caller;
                }
            }
        }
    }

    private static IEnumerable<string> ScanMethod(MethodBase method)
    {
        MethodBody? body;
        try
        {
            body = method.GetMethodBody();
        }
        catch
        {
            yield break;
        }
        if (body is null)
        {
            yield break;
        }

        var il = body.GetILAsByteArray();
        if (il is null || il.Length == 0)
        {
            yield break;
        }

        foreach (var token in EnumerateCallTokens(il))
        {
            if (!IsIgnoreQueryFiltersToken(method, token))
            {
                continue;
            }
            var declaringName = method.DeclaringType?.FullName ?? "<unknown>";
            // Trim compiler-generated async state machine / display class
            // suffixes back to the user-visible type, so the whitelist stays
            // readable. e.g. "MyType+<Foo>d__3" → "MyType".
            var plusIdx = declaringName.IndexOf('+', StringComparison.Ordinal);
            if (plusIdx > 0)
            {
                declaringName = declaringName[..plusIdx];
            }
            var methodName = UnmangleMethodName(method.Name, method.DeclaringType);
            yield return $"{declaringName}.{methodName}";
        }
    }

    private static string UnmangleMethodName(string rawName, Type? declaringType)
    {
        // Async state machines end up as "MoveNext" on a compiler-generated
        // nested type whose name embeds the original method name as
        // "<OriginalName>d__N". Reconstruct the user-facing method name so
        // the whitelist can reference async methods by their real name.
        if (rawName == "MoveNext" && declaringType is { Name: { } tn } && tn.StartsWith('<'))
        {
            var close = tn.IndexOf('>', StringComparison.Ordinal);
            if (close > 1)
            {
                return tn.Substring(1, close - 1);
            }
        }
        return rawName;
    }

    private static IEnumerable<int> EnumerateCallTokens(byte[] il)
    {
        var pos = 0;
        while (pos < il.Length)
        {
            short opCodeValue;
            if (il[pos] == 0xFE)
            {
                if (pos + 1 >= il.Length) { yield break; }
                opCodeValue = unchecked((short)(0xFE00 | il[pos + 1]));
                pos += 2;
            }
            else
            {
                opCodeValue = il[pos];
                pos += 1;
            }

            if (!OpCodeTable.TryGetValue(opCodeValue, out var opCode))
            {
                // Unknown opcode — abort this body; we cannot safely advance.
                yield break;
            }

            var opType = opCode.OperandType;

            // Capture the token before advancing past the operand.
            if ((opCode == OpCodes.Call || opCode == OpCodes.Callvirt)
                && opType == OperandType.InlineMethod)
            {
                if (pos + 4 > il.Length) { yield break; }
                var token = BitConverter.ToInt32(il, pos);
                pos += 4;
                yield return token;
                continue;
            }

            // Skip the operand based on its size.
            var operandSize = OperandSize(opType);
            if (operandSize < 0)
            {
                // InlineSwitch: int32 count followed by N int32 branches.
                if (pos + 4 > il.Length) { yield break; }
                var count = BitConverter.ToUInt32(il, pos);
                pos += 4;
                var total = (long)count * 4;
                if (pos + total > il.Length) { yield break; }
                pos += (int)total;
                continue;
            }
            if (pos + operandSize > il.Length) { yield break; }
            pos += operandSize;
        }
    }

    private static int OperandSize(OperandType type) => type switch
    {
        OperandType.InlineNone => 0,

        OperandType.ShortInlineBrTarget => 1,
        OperandType.ShortInlineI => 1,
        OperandType.ShortInlineVar => 1,

        OperandType.InlineVar => 2,

        OperandType.InlineBrTarget => 4,
        OperandType.InlineField => 4,
        OperandType.InlineI => 4,
        OperandType.InlineMethod => 4,
        OperandType.InlineSig => 4,
        OperandType.InlineString => 4,
        OperandType.InlineTok => 4,
        OperandType.InlineType => 4,
        OperandType.ShortInlineR => 4,

        OperandType.InlineI8 => 8,
        OperandType.InlineR => 8,

        OperandType.InlineSwitch => -1, // handled separately
        _ => 0,
    };

    private static bool IsIgnoreQueryFiltersToken(MethodBase containing, int token)
    {
        // A call to a generic method appears as a MethodSpec token; resolve it
        // via the containing method's module, which also correctly handles the
        // generic type/method arguments.
        var module = containing.Module;
        try
        {
            var genericTypeArgs = containing.DeclaringType?.GetGenericArguments();
            var genericMethodArgs = (containing as MethodInfo)?.GetGenericArguments();
            var resolved = module.ResolveMethod(token, genericTypeArgs, genericMethodArgs);
            if (resolved is null || resolved.Name != "IgnoreQueryFilters")
            {
                return false;
            }
            return resolved.DeclaringType?.FullName
                == "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions";
        }
        catch
        {
            return false;
        }
    }

    private static Dictionary<short, OpCode> BuildOpCodeTable()
    {
        var table = new Dictionary<short, OpCode>();
        foreach (var field in typeof(OpCodes).GetFields(
            BindingFlags.Public | BindingFlags.Static))
        {
            if (field.GetValue(null) is OpCode op)
            {
                table[op.Value] = op;
            }
        }
        return table;
    }

    private static Type[] SafeGetTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t is not null).Cast<Type>().ToArray();
        }
    }
}
