#region

using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

#endregion

namespace AvoidClaws.Analyzers;

/// <summary>
///     Flags Put(...) calls where an explicit cast feeding the argument doesn't match the bound overload's param type, e.g. <c> Put(c ? 0 : (ushort)x) </c> binding Put(int) and
///     writing 4 bytes instead of 2.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PutCastMismatchAnalyzer : DiagnosticAnalyzer
{
    private const           string   DiagnosticId             = "AC0001";
    private static readonly string[] TargetInterfaceTypePaths = new[] { "AvoidClaws.Data.State.ObjectState", "LiteNetLib.Utils.NetDataReader", "LiteNetLib.Utils.NetDataWriter" };

    private static readonly DiagnosticDescriptor BadOverloadRule = new DiagnosticDescriptor
        (
         DiagnosticId,
         "Put() cast doesn't match chosen overload",
         "Put resolves to Put({0}) but value is cast to {1}; it gets converted to {0}, so the bytes written won't match the intended type",
         "Serialization",
         DiagnosticSeverity.Error,
         true
        );

    private static readonly DiagnosticDescriptor BadTargetInterfacePathRule = new DiagnosticDescriptor
        (
         "MY0002",
         "TargetInterfaceTypePaths has a type path that cannot be found",
         "TargetInterfaceTypePaths item(s) {0} could not be found",
         "Configuration",
         DiagnosticSeverity.Error,
         customTags: ["CompilationEnd"],
         isEnabledByDefault: true
        );

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(BadOverloadRule, BadTargetInterfacePathRule);

    /// <summary> Registers invocation analysis </summary>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction
            (compilationContext =>
             {
                 List<INamedTypeSymbol> foundTargetInterfaceSymbols   = new List<INamedTypeSymbol>();
                 List<string>           missingTargetInterfaceSymbols = new List<string>();
                 foreach (string typePath in TargetInterfaceTypePaths)
                 {
                     INamedTypeSymbol? targetInterfaceSymbol = compilationContext.Compilation.GetTypeByMetadataName(typePath);
                     if (targetInterfaceSymbol is null)
                     {
                         missingTargetInterfaceSymbols.Add(typePath);
                         return;
                     }

                     foundTargetInterfaceSymbols.Add(targetInterfaceSymbol);
                 }

                 if (foundTargetInterfaceSymbols.Count < TargetInterfaceTypePaths.Length)
                 {
                     compilationContext.RegisterCompilationEndAction
                         (endContext =>
                          {
                              Diagnostic diag = Diagnostic.Create
                                  (
                                   BadTargetInterfacePathRule,
                                   Location.None,
                                   $"({string.Join(", ", missingTargetInterfaceSymbols)})"
                                  );

                              endContext.ReportDiagnostic(diag);
                          }
                         );
                 }

                 compilationContext.RegisterOperationAction(operationContext => { AnalyzeInvocation(operationContext, foundTargetInterfaceSymbols); }, OperationKind.Invocation);
             }
            );
    }

    /// <summary> Checks every argument of a Put call for mismatching explicit casts </summary>
    private static void AnalyzeInvocation(OperationAnalysisContext context, List<INamedTypeSymbol> targetInterfaceSymbols)
    {
        IInvocationOperation invocation = (IInvocationOperation)context.Operation;
        if (invocation.TargetMethod.Name != "Put")
            return;

        INamedTypeSymbol? containingType = context.ContainingSymbol as INamedTypeSymbol ?? context.ContainingSymbol?.ContainingType;

        if (containingType is null)
            return;

        bool foundAnyTargets = false;
        foreach (INamedTypeSymbol targetInterface in targetInterfaceSymbols)
        {
            if (containingType.AllInterfaces.Contains(targetInterface))
            {
                foundAnyTargets = true;
                break;
            }
        }

        if (!foundAnyTargets)
            return;

        foreach (IArgumentOperation argument in invocation.Arguments)
        {
            ITypeSymbol? paramType = argument.Parameter?.Type;
            if (paramType == null || paramType.TypeKind == TypeKind.TypeParameter)
                continue;

            List<IConversionOperation> casts = new List<IConversionOperation>();
            CollectFlowingCasts(argument.Value, casts);

            foreach (IConversionOperation cast in casts)
            {
                if (SymbolEqualityComparer.Default.Equals(cast.Type, paramType))
                    continue;

                context.ReportDiagnostic
                    (
                     Diagnostic.Create
                         (
                          BadOverloadRule,
                          cast.Syntax.GetLocation(),
                          paramType.ToDisplayString(),
                          cast.Type?.ToDisplayString() ?? "?"
                         )
                    );
            }
        }
    }

    /// <summary> Walks only operations whose value flows into the argument, collecting explicit casts </summary>
    private static void CollectFlowingCasts(IOperation? operation, List<IConversionOperation> casts)
    {
        switch (operation)
        {
            case null:
                return;
            case IConversionOperation conversion when !conversion.IsImplicit && conversion.Syntax.IsKind(SyntaxKind.CastExpression):
                casts.Add(conversion);
                return;
            case IConversionOperation conversion:
                CollectFlowingCasts(conversion.Operand, casts);
                return;
            case IConditionalOperation conditional:
                CollectFlowingCasts(conditional.WhenTrue,  casts);
                CollectFlowingCasts(conditional.WhenFalse, casts);
                return;
            case ICoalesceOperation coalesce:
                CollectFlowingCasts(coalesce.Value,    casts);
                CollectFlowingCasts(coalesce.WhenNull, casts);
                return;
            case ISwitchExpressionOperation switchExpression:
                foreach (ISwitchExpressionArmOperation arm in switchExpression.Arms)
                {
                    CollectFlowingCasts(arm.Value, casts);
                }

                return;
            case IBinaryOperation binary when binary.Type?.SpecialType != SpecialType.System_Boolean:
                CollectFlowingCasts(binary.LeftOperand,  casts);
                CollectFlowingCasts(binary.RightOperand, casts);
                return;
            case IUnaryOperation unary:
                CollectFlowingCasts(unary.Operand, casts);
                return;
            case IParenthesizedOperation parenthesized:
                CollectFlowingCasts(parenthesized.Operand, casts);
                return;
        }
    }
}