using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Logging;
using Mono.Cecil;
using Mono.Cecil.Cil;
using NineSolsAssist.Runtime;

namespace NineSolsAssist.Patcher
{
    public static class Patcher
    {
        private static readonly ManualLogSource Log = Logger.CreateLogSource("NineSolsAssist.Patcher");

        public static IEnumerable<string> TargetDLLs
        {
            get
            {
                return new[]
                {
                    "Assembly-CSharp.dll",
                    "rcg.rcgmakercore.Runtime.dll"
                };
            }
        }

        public static void Patch(ref AssemblyDefinition assembly)
        {
            if (assembly.Name.Name == "Assembly-CSharp")
            {
                PatchAssemblyCSharp(assembly);
                return;
            }

            if (assembly.Name.Name == "rcg.rcgmakercore.Runtime")
            {
                PatchRcgTime(assembly);
            }
        }

        private static void PatchAssemblyCSharp(AssemblyDefinition assembly)
        {
            TypeDefinition potion = FindType(assembly, "PotionContainer");
            if (potion == null)
            {
                Log.LogError("PotionContainer not found.");
                return;
            }

            MethodDefinition getCanDrink = FindMethod(potion, "get_CanDrink");
            MethodDefinition getDrinkTimesLeft = FindMethod(potion, "get_DrinkTimesLeft");
            MethodDefinition consume = FindMethod(potion, "ConsumeAndGetHealAmount");
            MethodDefinition gainFull = FindMethod(potion, "GainFull");
            MethodDefinition getMaxValue = FindMethod(potion, "get_maxValue");
            MethodReference getInfinitePipe = assembly.MainModule.ImportReference(
                typeof(RuntimeConfig).GetProperty(nameof(RuntimeConfig.InfinitePipe)).GetGetMethod());
            MethodReference getInfiniteJin = assembly.MainModule.ImportReference(
                typeof(RuntimeConfig).GetProperty(nameof(RuntimeConfig.InfiniteJin)).GetGetMethod());
            MethodReference overrideJinInt = assembly.MainModule.ImportReference(
                typeof(RuntimeConfig).GetMethod(nameof(RuntimeConfig.OverrideJinInt)));
            MethodReference overrideJinHasEnough = assembly.MainModule.ImportReference(
                typeof(RuntimeConfig).GetMethod(nameof(RuntimeConfig.OverrideJinHasEnough)));
            MethodReference tick = assembly.MainModule.ImportReference(
                typeof(RuntimeConfig).GetMethod(nameof(RuntimeConfig.Tick)));

            PatchJin(assembly, getInfiniteJin, overrideJinInt, overrideJinHasEnough);

            if (getCanDrink != null && getMaxValue != null)
            {
                InsertInfinitePipeCanDrinkFastPath(getCanDrink, getMaxValue, getInfinitePipe);
                Log.LogInfo("Patched PotionContainer.CanDrink with runtime infinite-pipe fast path.");
            }
            else
            {
                Log.LogError("PotionContainer.get_CanDrink or get_maxValue not found.");
            }

            if (getDrinkTimesLeft != null && getMaxValue != null)
            {
                InsertInfinitePipeDrinkTimesFastPath(getDrinkTimesLeft, getMaxValue, getInfinitePipe);
                Log.LogInfo("Patched PotionContainer.DrinkTimesLeft with runtime infinite-pipe fast path.");
            }
            else
            {
                Log.LogError("PotionContainer.get_DrinkTimesLeft or get_maxValue not found.");
            }

            if (consume != null && gainFull != null)
            {
                InsertConditionalGainFullBeforeReturns(consume, gainFull, getInfinitePipe);
                Log.LogInfo("Patched PotionContainer.ConsumeAndGetHealAmount to conditionally refill before returning.");
            }
            else
            {
                Log.LogError("PotionContainer.ConsumeAndGetHealAmount or GainFull not found.");
            }

            PatchGameLoopTick(FindType(assembly, "GameCore"), tick);
            PatchGameLoopTick(FindType(assembly, "TimePauseManager"), tick);
        }

        private static void PatchJin(
            AssemblyDefinition assembly,
            MethodReference getInfiniteJin,
            MethodReference overrideJinInt,
            MethodReference overrideJinHasEnough)
        {
            TypeDefinition playerGameData = FindType(assembly, "PlayerGamePlayData");
            PatchIntReturnsWithOverride(FindMethod(playerGameData, "get_CurrentGold"), overrideJinInt, "PlayerGamePlayData.CurrentGold");
            PatchIntSetterArgWithOverride(FindMethod(playerGameData, "set_CurrentGold"), overrideJinInt, "PlayerGamePlayData.CurrentGold setter");
            PatchSaveMetaDataGold(FindMethod(playerGameData, "SaveMetaData"), overrideJinInt);

            TypeDefinition goldPickUi = FindType(assembly, "GoldPickUI");
            PatchIntReturnsWithOverride(FindMethod(goldPickUi, "get_CurrentGoldAmount"), overrideJinInt, "GoldPickUI.CurrentGoldAmount");

            TypeDefinition currencyEntry = FindType(assembly, "ModifyScriptableDataIntEntry");
            PatchIntReturnsWithOverride(FindMethod(currencyEntry, "get_CurrentValue"), overrideJinInt, "ModifyScriptableDataIntEntry.CurrentValue");
            PatchBoolReturnsWithOverride(FindMethod(currencyEntry, "get_HasEnough"), overrideJinHasEnough, "ModifyScriptableDataIntEntry.HasEnough");
            InsertInfiniteJinConsumeFastPath(FindMethod(currencyEntry, "ConsumeCheck"), getInfiniteJin);
        }

        private static void PatchRcgTime(AssemblyDefinition assembly)
        {
            TypeDefinition rcgTime = FindType(assembly, "RCGTime");
            if (rcgTime == null)
            {
                Log.LogError("RCGTime not found.");
                return;
            }

            MethodDefinition setTimeScaleUnsafe = FindMethod(rcgTime, "SetTimeScaleUnsafe");
            FieldDefinition timeScaleField = rcgTime.Fields.FirstOrDefault(f => f.Name == "_timeScale");
            MethodDefinition setTimeScale = FindMethod(rcgTime, "set_timeScale");
            MethodDefinition getGlobalSimulationSpeed = FindMethod(rcgTime, "get_GlobalSimulationSpeed");
            MethodReference applySpeed = assembly.MainModule.ImportReference(
                typeof(RuntimeConfig).GetMethod(nameof(RuntimeConfig.ApplySpeed)));

            if (setTimeScaleUnsafe == null || timeScaleField == null || setTimeScale == null || getGlobalSimulationSpeed == null)
            {
                Log.LogError("Could not find all RCGTime members needed for speed patch.");
                return;
            }

            MethodBody body = setTimeScaleUnsafe.Body;
            body.Instructions.Clear();
            body.ExceptionHandlers.Clear();
            body.Variables.Clear();
            body.InitLocals = false;

            ILProcessor il = body.GetILProcessor();
            il.Append(il.Create(OpCodes.Ldarg_0));
            il.Append(il.Create(OpCodes.Call, applySpeed));
            il.Append(il.Create(OpCodes.Stsfld, timeScaleField));
            il.Append(il.Create(OpCodes.Ldsfld, timeScaleField));
            il.Append(il.Create(OpCodes.Call, getGlobalSimulationSpeed));
            il.Append(il.Create(OpCodes.Mul));
            il.Append(il.Create(OpCodes.Call, setTimeScale));
            il.Append(il.Create(OpCodes.Ret));

            Log.LogInfo("Patched RCGTime.SetTimeScaleUnsafe with runtime speed multiplier.");
        }

        private static void PatchIntReturnsWithOverride(MethodDefinition method, MethodReference overrideInt, string label)
        {
            if (method == null)
            {
                Log.LogError($"{label} method not found for Jin patch.");
                return;
            }

            ILProcessor il = method.Body.GetILProcessor();
            foreach (Instruction ret in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToArray())
            {
                il.InsertBefore(ret, il.Create(OpCodes.Call, overrideInt));
            }

            Log.LogInfo($"Patched {label} with runtime Jin override.");
        }

        private static void PatchBoolReturnsWithOverride(MethodDefinition method, MethodReference overrideBool, string label)
        {
            if (method == null)
            {
                Log.LogError($"{label} method not found for Jin patch.");
                return;
            }

            ILProcessor il = method.Body.GetILProcessor();
            foreach (Instruction ret in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToArray())
            {
                il.InsertBefore(ret, il.Create(OpCodes.Call, overrideBool));
            }

            Log.LogInfo($"Patched {label} with runtime Jin override.");
        }

        private static void PatchIntSetterArgWithOverride(MethodDefinition method, MethodReference overrideInt, string label)
        {
            if (method == null || method.Parameters.Count == 0)
            {
                Log.LogError($"{label} method not found for Jin patch.");
                return;
            }

            ILProcessor il = method.Body.GetILProcessor();
            Instruction first = method.Body.Instructions.First();
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Call, overrideInt));
            il.InsertBefore(first, il.Create(OpCodes.Starg_S, method.Parameters[0]));
            Log.LogInfo($"Patched {label} to store runtime Jin amount.");
        }

        private static void PatchSaveMetaDataGold(MethodDefinition method, MethodReference overrideInt)
        {
            if (method == null)
            {
                Log.LogError("PlayerGamePlayData.SaveMetaData not found for Jin patch.");
                return;
            }

            ILProcessor il = method.Body.GetILProcessor();
            int patched = 0;
            foreach (Instruction instruction in method.Body.Instructions.Where(IsSaveSlotGoldStore).ToArray())
            {
                il.InsertBefore(instruction, il.Create(OpCodes.Call, overrideInt));
                patched++;
            }

            if (patched == 0)
            {
                Log.LogError("SaveSlotMetaData.gold store not found for Jin patch.");
                return;
            }

            Log.LogInfo("Patched PlayerGamePlayData.SaveMetaData to save runtime Jin amount.");
        }

        private static bool IsSaveSlotGoldStore(Instruction instruction)
        {
            if (instruction.OpCode != OpCodes.Stfld)
            {
                return false;
            }

            return instruction.Operand is FieldReference field
                && field.Name == "gold"
                && field.DeclaringType.Name == "SaveSlotMetaData";
        }

        private static void InsertInfiniteJinConsumeFastPath(MethodDefinition method, MethodReference getInfiniteJin)
        {
            if (method == null)
            {
                Log.LogError("ModifyScriptableDataIntEntry.ConsumeCheck not found for Jin patch.");
                return;
            }

            ILProcessor il = method.Body.GetILProcessor();
            Instruction first = method.Body.Instructions.First();
            Instruction continueOriginal = il.Create(OpCodes.Nop);

            il.InsertBefore(first, il.Create(OpCodes.Call, getInfiniteJin));
            il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, continueOriginal));
            il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_1));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            il.InsertBefore(first, continueOriginal);
            Log.LogInfo("Patched ModifyScriptableDataIntEntry.ConsumeCheck to skip Jin subtraction.");
        }

        private static void InsertInfinitePipeCanDrinkFastPath(MethodDefinition method, MethodDefinition getMaxValue, MethodReference getInfinitePipe)
        {
            ILProcessor il = method.Body.GetILProcessor();
            Instruction first = method.Body.Instructions.First();
            Instruction continueOriginal = il.Create(OpCodes.Nop);

            il.InsertBefore(first, il.Create(OpCodes.Call, getInfinitePipe));
            il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, continueOriginal));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(first, il.Create(OpCodes.Call, getMaxValue));
            il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_0));
            il.InsertBefore(first, il.Create(OpCodes.Cgt));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            il.InsertBefore(first, continueOriginal);
        }

        private static void InsertInfinitePipeDrinkTimesFastPath(MethodDefinition method, MethodDefinition getMaxValue, MethodReference getInfinitePipe)
        {
            ILProcessor il = method.Body.GetILProcessor();
            Instruction first = method.Body.Instructions.First();
            Instruction continueOriginal = il.Create(OpCodes.Nop);

            il.InsertBefore(first, il.Create(OpCodes.Call, getInfinitePipe));
            il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, continueOriginal));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(first, il.Create(OpCodes.Call, getMaxValue));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            il.InsertBefore(first, continueOriginal);
        }

        private static void InsertConditionalGainFullBeforeReturns(MethodDefinition consume, MethodDefinition gainFull, MethodReference getInfinitePipe)
        {
            ILProcessor il = consume.Body.GetILProcessor();
            Instruction[] returns = consume.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToArray();

            foreach (Instruction ret in returns)
            {
                Instruction firstInserted = il.Create(OpCodes.Call, getInfinitePipe);
                Instruction skip = il.Create(OpCodes.Nop);
                il.InsertBefore(ret, firstInserted);
                il.InsertBefore(ret, il.Create(OpCodes.Brfalse_S, skip));
                Instruction loadThis = il.Create(OpCodes.Ldarg_0);
                Instruction callGainFull = il.Create(OpCodes.Call, gainFull);
                il.InsertBefore(ret, loadThis);
                il.InsertBefore(ret, callGainFull);
                il.InsertBefore(ret, skip);
                RedirectBranches(consume, ret, firstInserted);
            }
        }

        private static void RedirectBranches(MethodDefinition method, Instruction oldTarget, Instruction newTarget)
        {
            foreach (Instruction instruction in method.Body.Instructions)
            {
                if (instruction.Operand == oldTarget)
                {
                    instruction.Operand = newTarget;
                    continue;
                }

                if (instruction.Operand is Instruction[] targets)
                {
                    for (int i = 0; i < targets.Length; i++)
                    {
                        if (targets[i] == oldTarget)
                        {
                            targets[i] = newTarget;
                        }
                    }
                }
            }
        }

        private static void PatchGameLoopTick(TypeDefinition type, MethodReference tick)
        {
            MethodDefinition update = FindMethod(type, "Update");
            if (update == null)
            {
                Log.LogWarning($"{type?.Name ?? "<null>"}.Update not found; runtime reload tick not patched there.");
                return;
            }

            ILProcessor il = update.Body.GetILProcessor();
            Instruction first = update.Body.Instructions.First();
            il.InsertBefore(first, il.Create(OpCodes.Call, tick));
            Log.LogInfo($"Patched {type.Name}.Update to call runtime config tick.");
        }

        private static TypeDefinition FindType(AssemblyDefinition assembly, string name)
        {
            return assembly.MainModule.Types.FirstOrDefault(t => t.Name == name || t.FullName == name);
        }

        private static MethodDefinition FindMethod(TypeDefinition type, string name)
        {
            return type?.Methods.FirstOrDefault(m => m.Name == name);
        }
    }
}
