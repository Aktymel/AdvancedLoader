using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace AdvancedLoader
{
    internal sealed class OutfitLoadContext
    {
        public ChaFileControl Target;
        public List<CardOutfit> CardOutfits;
        public Dictionary<int, int> SourceToTarget;
        public ClothesPart ClothesParts = ClothesPart.All;
        public AccessoryMode Accessories;
        public AccessoryPlacement Placement;
        public int Shift;
        public IEnumerable<int> SelectedSlots;
        public Dictionary<int, string> Groups;
        public Dictionary<int, List<IList<int>>> Blocks;

        public List<byte[]> Before;
        public Dictionary<int, Dictionary<int, int>> AccessoryTargets = new Dictionary<int, Dictionary<int, int>>();
        public int FinalCount;
    }

    internal static class Hooks
    {
        internal static AccessoryLoadContext Active;
        internal static PartsLoadContext Parts;
        internal static OutfitLoadContext Outfits;

        internal static bool ReadingCard;

        private static List<ChaFileAccessory.PartsInfo> _before;
        private static ChaFileBody _bodyBefore;
        private static ChaFileFace _faceBefore;
        private static ChaFileHair _hairBefore;
        private static ChaFileClothes _clothesBefore;
        private static ChaFile _pendingTarget;
        private static List<ChaFileAccessory.PartsInfo> _pendingResult;
        private static ChaFile _pendingOutfitTarget;

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Studio.MPCharCtrl.CostumeInfo), nameof(Studio.MPCharCtrl.CostumeInfo.Init))]
        private static void CostumeInfoInitPostfix(object __instance)
        {
            StudioOutfitPanel.Set(__instance);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Studio.CharaList), nameof(Studio.CharaList.InitCharaList))]
        private static void CharaListInitPostfix(Studio.CharaList __instance)
        {
            StudioCharaPanel.Add(__instance);
        }

        internal static LimitedLoadContext Limited;

        [HarmonyPrefix]
        [HarmonyPatch(typeof(ChaFileControl), nameof(ChaFileControl.LoadCharaFile), typeof(string), typeof(byte), typeof(bool), typeof(bool))]
        private static bool LoadCharaFilePrefix(ChaFileControl __instance, string filename, ref bool __result)
        {
            var limited = Limited;
            if (limited == null || limited.Target != __instance) return true;
            // LoadFileLimited reads the card with LoadCharaFile into its own ChaFileControl
            Limited = null;
            LimitedCardData.Begin(__instance, limited.Character);
            try
            {
#if KK
                __result = __instance.LoadFileLimited(filename, limited.Sex, limited.Face, limited.Body, limited.Hair, limited.Parameter, limited.Coordinate);
#else
                __result = __instance.LoadFileLimited(filename, limited.Sex, limited.Face, limited.Body, limited.Hair, limited.Parameter, limited.Coordinate, false);
#endif
            }
            finally
            {
                LimitedCardData.End();
            }
            return false;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(ChaCustom.clothesFileControl), "Start")]
        private static void ClothesFileControlStartPostfix(ChaCustom.clothesFileControl __instance)
        {
            if (__instance.kindSet != ChaCustom.clothesFileControl.SettingKind.load) return;
            NativeLoadPanels.FreeHPanel = __instance;
            NativeLoadPanels.FreeHSceneName = NativeLoadPanels.AddSceneName;
        }

        [HarmonyPrefix]
#if KK
        [HarmonyPatch(typeof(ChaFileControl), nameof(ChaFileControl.LoadFileLimited), typeof(string), typeof(byte), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool))]
#else
        [HarmonyPatch(typeof(ChaFileControl), nameof(ChaFileControl.LoadFileLimited), typeof(string), typeof(byte), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool))]
#endif
        private static void LoadFileLimitedPrefix(ChaFileControl __instance)
        {
            _bodyBefore = null;
            _faceBefore = null;
            _hairBefore = null;
            if (ReadingCard) return;

            if (Parts != null && Parts.Target == __instance)
            {
                // LoadFileLimited replaces these objects instead of changing them, so keeping the references is enough
                if (Parts.BodyParts != BodyPart.All) _bodyBefore = __instance.custom.body;
                if (Parts.FaceParts != FacePart.All) _faceBefore = __instance.custom.face;
                if (Parts.HairParts != HairPart.All) _hairBefore = __instance.custom.hair;
            }

            if (Outfits != null && Outfits.Target == __instance)
                Outfits.Before = __instance.coordinate.Select(x => x.SaveBytes()).ToList();
        }

        // First: KKAPI reloads plugins in its postfix (KK/KKS). Last: data copied later
        [HarmonyPostfix, HarmonyPriority(Priority.First)]
#if KK
        [HarmonyPatch(typeof(ChaFileControl), nameof(ChaFileControl.LoadFileLimited), typeof(string), typeof(byte), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool))]
#else
        [HarmonyPatch(typeof(ChaFileControl), nameof(ChaFileControl.LoadFileLimited), typeof(string), typeof(byte), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool))]
#endif
        private static void KeepPluginDataFirstPostfix(ChaFileControl __instance)
        {
            if (!ReadingCard && Parts?.Target == __instance) Diag.Log($"Breast first thing after the game load {BodyFaceParts.DescribeBreast(__instance.custom.body)}");
            if (!ReadingCard) LimitedCardData.CopyTo(__instance);
            KeepPluginData(__instance);
        }

        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
#if KK
        [HarmonyPatch(typeof(ChaFileControl), nameof(ChaFileControl.LoadFileLimited), typeof(string), typeof(byte), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool))]
#else
        [HarmonyPatch(typeof(ChaFileControl), nameof(ChaFileControl.LoadFileLimited), typeof(string), typeof(byte), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool))]
#endif
        private static void KeepPluginDataLastPostfix(ChaFileControl __instance) => KeepPluginData(__instance);

        private static void KeepPluginData(ChaFileControl chaFile)
        {
            if (Parts?.KeptPluginData == null || ReadingCard || Parts.Target != chaFile) return;
            OtherPlugins.PutBack(chaFile, Parts.KeptPluginData);
        }

        [HarmonyPostfix]
#if KK
        [HarmonyPatch(typeof(ChaFileControl), nameof(ChaFileControl.LoadFileLimited), typeof(string), typeof(byte), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool))]
#else
        [HarmonyPatch(typeof(ChaFileControl), nameof(ChaFileControl.LoadFileLimited), typeof(string), typeof(byte), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool))]
#endif
        private static void LoadFileLimitedPostfix(ChaFileControl __instance, bool face, bool body, bool hair, bool coordinate)
        {
            if (ReadingCard) return;
            RestoreUntickedParts(__instance, face, body, hair);
            if (coordinate && Outfits != null && Outfits.Target == __instance && Outfits.Before != null) RebuildOutfits(__instance, Outfits);
        }

        private static void RestoreUntickedParts(ChaFileControl target, bool face, bool body, bool hair)
        {
            try
            {
                if (body && _bodyBefore != null && target.custom.body != _bodyBefore)
                {
                    Diag.Log($"Breast from the card {BodyFaceParts.DescribeBreast(target.custom.body)}, before {BodyFaceParts.DescribeBreast(_bodyBefore)}");
                    BodyFaceParts.RestoreUnticked(target.custom.body, _bodyBefore, Parts.BodyParts);
                    Diag.Log($"Breast after keeping unticked parts {BodyFaceParts.DescribeBreast(target.custom.body)}");
                }
                if (face && _faceBefore != null && target.custom.face != _faceBefore)
                    BodyFaceParts.RestoreUnticked(target.custom.face, _faceBefore, Parts.FaceParts);
                if (hair && _hairBefore != null && target.custom.hair != _hairBefore)
                    HairParts.RestoreUnticked(target.custom.hair, _hairBefore, Parts.HairParts);
            }
            catch (Exception ex)
            {
                AdvancedLoaderPlugin.Logger.LogError($"Failed to keep body/face/hair parts: {ex}");
            }
            finally
            {
                _bodyBefore = null;
                _faceBefore = null;
                _hairBefore = null;
            }
        }

        private static void RebuildOutfits(ChaFileControl target, OutfitLoadContext context)
        {
            try
            {
                var version = ChaFileDefine.ChaFileCoordinateVersion;
                var sourceFor = context.SourceToTarget.ToDictionary(x => x.Value, x => x.Key);
                var count = Math.Max(context.Before.Count, sourceFor.Count == 0 ? 0 : sourceFor.Keys.Max() + 1);
                var outfits = new ChaFileCoordinate[count];

                for (var t = 0; t < count; t++)
                {
                    var kept = new ChaFileCoordinate();
                    if (t < context.Before.Count) kept.LoadBytes(context.Before[t], version);

                    if (!sourceFor.TryGetValue(t, out var s) || s >= context.CardOutfits.Count)
                    {
                        outfits[t] = kept;
                        continue;
                    }

                    var loaded = new ChaFileCoordinate();
                    loaded.LoadBytes(context.CardOutfits[s].Bytes, version);
                    if (context.ClothesParts != ClothesPart.All) ClothesParts.RestoreUnticked(loaded.clothes, kept.clothes, context.ClothesParts);

                    var accessories = AccessoryData.Combine(context.Accessories, context.Placement, context.Shift, AccessoryData.ReadSlots(kept),
                        context.CardOutfits[s].Accessories, context.SelectedSlots, out var targetToSource,
                        context.Groups != null && context.Groups.TryGetValue(t, out var groups) ? groups : null,
                        context.Blocks != null && context.Blocks.TryGetValue(s, out var blocks) ? blocks : null);
                    AccessoryData.Write(loaded, accessories);
                    context.AccessoryTargets[t] = targetToSource;
                    outfits[t] = loaded;
                }

                target.coordinate = outfits;
                context.FinalCount = count;
                _pendingOutfitTarget = target;
            }
            catch (Exception ex)
            {
                AdvancedLoaderPlugin.Logger.LogError($"Failed to rebuild outfits: {ex}");
            }
        }

        private static void RestoreUntickedClothes(ChaFileClothes loaded)
        {
            if (_clothesBefore == null || Parts == null) return;
            try
            {
                ClothesParts.RestoreUnticked(loaded, _clothesBefore, Parts.ClothesParts);
            }
            catch (Exception ex)
            {
                AdvancedLoaderPlugin.Logger.LogError($"Failed to keep clothes pieces: {ex}");
            }
            finally
            {
                _clothesBefore = null;
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(ChaFileCoordinate), nameof(ChaFileCoordinate.LoadFile), typeof(string))]
        private static void CoordinateLoadFilePrefix(ChaFileCoordinate __instance)
        {
            _before = null;
            if (ReadingCard) return;
            if (Parts != null && Parts.CoordinateTarget == __instance)
                _clothesBefore = Parts.ClothesParts != ClothesPart.All ? ClothesParts.Copy(__instance.clothes) : null;
            if (Active == null || Active.Target.nowCoordinate != __instance) return;
            Snapshot(__instance);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(ChaFileCoordinate), nameof(ChaFileCoordinate.LoadFile), typeof(string))]
        private static void CoordinateLoadFilePostfix(ChaFileCoordinate __instance)
        {
            if (ReadingCard) return;
            if (Parts != null && Parts.CoordinateTarget == __instance) RestoreUntickedClothes(__instance.clothes);
            if (_before == null) return;
            PrepareResult(Active.Target.chaFile);
        }

        private static void Snapshot(ChaFileCoordinate coordinate)
        {
            try
            {
                _before = AccessoryData.ReadSlots(coordinate);
            }
            catch (Exception ex)
            {
                AdvancedLoaderPlugin.Logger.LogError($"Failed to read current accessories: {ex}");
            }
        }

        private static void PrepareResult(ChaFile target)
        {
            var before = _before;
            _before = null;

            try
            {
                var context = Active;
                var result = AccessoryData.Combine(context.Mode, context.Placement, context.Shift, before,
                    context.CardSlots ?? new List<ChaFileAccessory.PartsInfo>(), context.SelectedSlots, out var targetToSource, context.Groups, context.Blocks);
                context.Result = result;
                context.TargetToSource = targetToSource;
                _pendingTarget = target;
                _pendingResult = result;
            }
            catch (Exception ex)
            {
                AdvancedLoaderPlugin.Logger.LogError($"Failed to load selected accessories: {ex}");
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(ChaControl), nameof(ChaControl.Reload))]
        private static void ReloadPostfix(ChaControl __instance)
        {
            try
            {
                if (_pendingTarget != null && __instance.chaFile == _pendingTarget)
                {
                    var result = _pendingResult;
                    _pendingTarget = null;
                    _pendingResult = null;
                    // The game copies the worn outfit back into the character's outfit list after Reload (AssignCoordinate)
                    AccessoryData.Write(__instance.nowCoordinate, result);
                    MoreAccessoriesBridge.Sync(__instance);
                    __instance.ChangeAccessory(true);
                }
                else if (_pendingOutfitTarget != null && __instance.chaFile == _pendingOutfitTarget)
                {
                    _pendingOutfitTarget = null;
                    MoreAccessoriesBridge.Sync(__instance);
                    __instance.ChangeAccessory(true);
                }
            }
            catch (Exception ex)
            {
                AdvancedLoaderPlugin.Logger.LogError($"Failed to refresh accessories: {ex}");
            }
        }
    }
}
