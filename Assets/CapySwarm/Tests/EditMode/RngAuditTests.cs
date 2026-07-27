using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using NUnit.Framework;
using CapySwarm.Game;
using CapySwarm.Types;

namespace CapySwarm.Tests
{
    [TestFixture]
    public sealed class RngAuditTests
    {
        // All three sites below used to construct their own ad-hoc
        // `new Random()` fallback when the caller passed no explicit rng — AbilityEffectContext.cs:60,
        // AbilityRerollService.cs:54, and AbilityChoiceSystem.cs:55's static fallback field. They were
        // routed through GameRng.Shared instead (the one DemoRng-aware source GameRng itself already
        // used), so none of them construct System.Random directly anymore, which cleared these
        // exemptions in one stroke. Left as an empty allow-list (rather than deleted) so a future
        // regression that reintroduces an ad-hoc `new Random()` at any of these sites fails this audit
        // immediately instead of silently needing a new exemption.
        private static readonly HashSet<string> AllowedSystemRandomFallbackSites = new HashSet<string>();

        [Test]
        public void RuntimeAssembly_DoesNotReferenceUnityEngineRandom()
        {
            var violations = new List<string>();

            foreach (string signatureReference in RuntimeSignatureReferences(typeof(UnityEngine.Random)))
                violations.Add(signatureReference);

            foreach (MethodBase method in RuntimeMethods())
            {
                foreach (ResolvedInstruction instruction in ResolveInstructions(method))
                {
                    if (ReferencesType(instruction.Member, typeof(UnityEngine.Random)))
                        violations.Add($"{FormatMethod(method)} -> {FormatMember(instruction.Member)}");
                }
            }

            Assert.IsEmpty(violations, "gameplay randomness must route through GameRng, not UnityEngine.Random.\n" + string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAssembly_ConstructsSystemRandomOnlyAtApprovedSites()
        {
            var violations = new List<string>();

            foreach (MethodBase method in RuntimeMethods())
            {
                foreach (ResolvedInstruction instruction in ResolveInstructions(method))
                {
                    if (!instruction.OpCode.Equals(OpCodes.Newobj))
                        continue;

                    if (!(instruction.Member is ConstructorInfo ctor) || ctor.DeclaringType != typeof(Random))
                        continue;

                    if (!IsAllowedSystemRandomConstruction(method))
                        violations.Add($"{FormatMethod(method)} -> {FormatMember(ctor)}");
                }
            }

            Assert.IsEmpty(violations, "new System.Random() is allowed only in GameRng/DemoRng.\n" + string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAndCoreAssemblyAnchors_AreDistinct()
        {
            Assert.AreNotSame(typeof(GameController).Assembly, typeof(RuntimeMarker).Assembly,
                "RNG audit anchors must cover distinct Runtime and Core assemblies.");
        }

        private static bool IsAllowedSystemRandomConstruction(MethodBase method)
        {
            Type declaringType = method.DeclaringType;
            if (declaringType == typeof(GameRng) || declaringType == typeof(DemoRng))
                return true;

            return AllowedSystemRandomFallbackSites.Contains(MethodKey(method));
        }

        private static IEnumerable<string> RuntimeSignatureReferences(Type target)
        {
            const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                       BindingFlags.Static | BindingFlags.DeclaredOnly;

            foreach (Type type in RuntimeAndCoreTypes())
            {
                if (TypeReferences(type.BaseType, target))
                    yield return $"{type.FullName} base type references {target.FullName}";

                foreach (FieldInfo field in type.GetFields(Flags))
                {
                    if (TypeReferences(field.FieldType, target))
                        yield return $"{type.FullName}.{field.Name} field references {target.FullName}";
                }

                foreach (PropertyInfo property in type.GetProperties(Flags))
                {
                    if (TypeReferences(property.PropertyType, target))
                        yield return $"{type.FullName}.{property.Name} property references {target.FullName}";
                }

                foreach (MethodBase method in MethodsForType(type))
                {
                    if (method is MethodInfo methodInfo && TypeReferences(methodInfo.ReturnType, target))
                        yield return $"{FormatMethod(method)} return type references {target.FullName}";

                    ParameterInfo[] parameters = method.GetParameters();
                    for (int i = 0; i < parameters.Length; i++)
                    {
                        if (TypeReferences(parameters[i].ParameterType, target))
                            yield return $"{FormatMethod(method)} parameter {parameters[i].Name} references {target.FullName}";
                    }
                }
            }
        }

        private static IEnumerable<MethodBase> RuntimeMethods()
        {
            foreach (Type type in RuntimeAndCoreTypes())
            {
                foreach (MethodBase method in MethodsForType(type))
                    yield return method;
            }
        }

        // GameController anchors CapySwarm.Runtime; RuntimeMarker anchors CapySwarm.Core, where
        // most of the engine-free deterministic logic now lives. The audit must cover both
        // so a stray System.Random/UnityEngine.Random in Core can't evade it.
        private static IEnumerable<Type> RuntimeAndCoreTypes()
        {
            var seen = new HashSet<Type>();

            foreach (Type type in typeof(GameController).Assembly.GetTypes())
            {
                if (seen.Add(type))
                    yield return type;
            }

            foreach (Type type in typeof(RuntimeMarker).Assembly.GetTypes())
            {
                if (seen.Add(type))
                    yield return type;
            }
        }

        private static IEnumerable<MethodBase> MethodsForType(Type type)
        {
            const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                       BindingFlags.Static | BindingFlags.DeclaredOnly;

            foreach (ConstructorInfo ctor in type.GetConstructors(Flags))
                yield return ctor;

            ConstructorInfo staticCtor = type.TypeInitializer;
            if (staticCtor != null)
                yield return staticCtor;

            foreach (MethodInfo method in type.GetMethods(Flags))
            {
                if (!method.IsAbstract)
                    yield return method;
            }
        }

        private static IEnumerable<ResolvedInstruction> ResolveInstructions(MethodBase method)
        {
            MethodBody body = method.GetMethodBody();
            if (body == null)
                yield break;

            byte[] il = body.GetILAsByteArray();
            if (il == null)
                yield break;

            Type[] typeArgs = method.DeclaringType != null && method.DeclaringType.IsGenericType
                ? method.DeclaringType.GetGenericArguments()
                : Type.EmptyTypes;
            Type[] methodArgs = method is MethodInfo info && info.IsGenericMethod
                ? info.GetGenericArguments()
                : Type.EmptyTypes;

            int offset = 0;
            while (offset < il.Length)
            {
                OpCode opCode = ReadOpCode(il, ref offset);
                int operandOffset = offset;

                switch (opCode.OperandType)
                {
                    case OperandType.InlineField:
                    case OperandType.InlineMethod:
                    case OperandType.InlineTok:
                    case OperandType.InlineType:
                        int token = BitConverter.ToInt32(il, operandOffset);
                        MemberInfo member = ResolveMember(method.Module, token, typeArgs, methodArgs);
                        if (member != null)
                            yield return new ResolvedInstruction(opCode, member);
                        offset += 4;
                        break;
                    case OperandType.InlineSwitch:
                        int count = BitConverter.ToInt32(il, operandOffset);
                        offset += 4 + (count * 4);
                        break;
                    default:
                        offset += OperandSize(opCode.OperandType);
                        break;
                }
            }
        }

        private static OpCode ReadOpCode(byte[] il, ref int offset)
        {
            byte first = il[offset++];
            if (first != 0xFE)
                return OneByteOpCodes[first];

            byte second = il[offset++];
            return TwoByteOpCodes[second];
        }

        private static MemberInfo ResolveMember(Module module, int token, Type[] typeArgs, Type[] methodArgs)
        {
            try
            {
                return module.ResolveMember(token, typeArgs, methodArgs);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static bool ReferencesType(MemberInfo member, Type target)
        {
            switch (member)
            {
                case Type type:
                    return type == target;
                case MethodBase method:
                    return method.DeclaringType == target;
                case FieldInfo field:
                    return field.DeclaringType == target || field.FieldType == target;
                default:
                    return false;
            }
        }

        private static bool TypeReferences(Type candidate, Type target)
        {
            if (candidate == null)
                return false;

            if (candidate == target)
                return true;

            if (candidate.HasElementType)
                return TypeReferences(candidate.GetElementType(), target);

            if (!candidate.IsGenericType)
                return false;

            Type[] args = candidate.GetGenericArguments();
            for (int i = 0; i < args.Length; i++)
            {
                if (TypeReferences(args[i], target))
                    return true;
            }

            return false;
        }

        private static int OperandSize(OperandType operandType)
        {
            switch (operandType)
            {
                case OperandType.InlineNone:
                    return 0;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    return 1;
                case OperandType.InlineVar:
                    return 2;
                case OperandType.InlineBrTarget:
                case OperandType.InlineI:
                case OperandType.ShortInlineR:
                case OperandType.InlineSig:
                case OperandType.InlineString:
                    return 4;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    return 8;
                default:
                    throw new NotSupportedException($"Unhandled IL operand type: {operandType}");
            }
        }

        private static string FormatMethod(MethodBase method)
        {
            return MethodKey(method);
        }

        private static string MethodKey(MethodBase method)
        {
            return $"{method.DeclaringType?.FullName}::{method.Name}";
        }

        private static string FormatMember(MemberInfo member)
        {
            return $"{member.DeclaringType?.FullName ?? member.Module.Name}::{member.Name}";
        }

        private readonly struct ResolvedInstruction
        {
            public ResolvedInstruction(OpCode opCode, MemberInfo member)
            {
                OpCode = opCode;
                Member = member;
            }

            public OpCode OpCode { get; }
            public MemberInfo Member { get; }
        }

        private static readonly OpCode[] OneByteOpCodes = BuildOpCodeMap(twoByte: false);
        private static readonly OpCode[] TwoByteOpCodes = BuildOpCodeMap(twoByte: true);

        private static OpCode[] BuildOpCodeMap(bool twoByte)
        {
            var map = new OpCode[256];
            FieldInfo[] fields = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static);
            for (int i = 0; i < fields.Length; i++)
            {
                if (!(fields[i].GetValue(null) is OpCode opCode))
                    continue;

                ushort value = unchecked((ushort)opCode.Value);
                bool isTwoByte = (value & 0xFF00) == 0xFE00;
                if (isTwoByte == twoByte)
                    map[value & 0xFF] = opCode;
            }

            return map;
        }
    }
}
