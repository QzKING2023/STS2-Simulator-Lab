#if SOLVER_GATE
using System.Reflection;
using CombatSolver;
using HarmonyLib;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
namespace OfflineSearchHarness;
internal static partial class Program {
 static void ConstantIntentControls(){
  var checker=typeof(IntentForecaster).GetMethod("IsKnownConstantIntent",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
  if(checker is null){Write("constant-intent-controls.json",new{outcome="Unsupported",stableErrorCode="SOLVER-API-001",reason="the pinned solver does not expose IntentForecaster.IsKnownConstantIntent; no equivalent API was inferred"});return;}
  bool Known(object intent)=>(bool)checker.Invoke(null,[intent])!;
  int variable=8;var fixedIntent=new SingleAttackIntent(8);var dynamicIntent=new SingleAttackIntent(()=>variable);
  var checks=new List<bool>{Known(fixedIntent),Known(new SingleAttackIntent(0)),!Known(dynamicIntent)};
  variable=9;checks.Add(!Known(dynamicIntent));
  var method=fixedIntent.DamageCalc!.Method;var h=new Harmony("Lab.ConstantIntent.NegativeControl");
  try{h.Patch(method,prefix:new HarmonyMethod(typeof(Program),nameof(ConstantIntentNoop)));checks.Add(!Known(fixedIntent));}
  finally{h.Unpatch(method,HarmonyPatchType.All,h.Id);}
  checks.Add(Known(fixedIntent));
  if(checks.Any(x=>!x))throw new InvalidOperationException("Constant intent provenance controls failed");
  Write("constant-intent-controls.json",new{passed=checks.Count,negative=3,positive=3,actualHarmonyInjection=true,businessDispatch=0,methodToken=method.MetadataToken,mvid=method.Module.ModuleVersionId,scope="integer constructor vs mutable delegate and unknown patch; no forecast/native equality claimed"});
 }
 static void ConstantIntentNoop(){}
}
#endif
