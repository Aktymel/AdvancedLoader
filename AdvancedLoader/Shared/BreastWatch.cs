#if DEBUG && (KKS || KK)
using HarmonyLib;
using KKAPI.Chara;

namespace AdvancedLoader
{
    internal static class BreastWatch
    {
        public static ChaControl Target;

        public static void Patch(Harmony harmony)
        {
            var reload = AccessTools.Method(typeof(CharaCustomFunctionController), "OnReloadInternal", new[] { typeof(KKAPI.GameMode) });
            if (reload != null)
                harmony.Patch(reload, new HarmonyMethod(typeof(BreastWatch), nameof(Prefix)), new HarmonyMethod(typeof(BreastWatch), nameof(Postfix)));
        }

        private static void Prefix(CharaCustomFunctionController __instance, out string __state)
        {
            __state = Target != null && __instance.ChaControl == Target ? BodyFaceParts.DescribeBreast(Target.chaFile.custom.body) : null;
            if (__state != null && __instance.GetType().FullName.Contains("Pushup"))
                Diag.Log($"Pushup reload at frame {UnityEngine.Time.frameCount}, maintain {__instance.ControllerRegistration.MaintainState}, breast {__state}");
        }

        private static void Postfix(CharaCustomFunctionController __instance, string __state)
        {
            if (__state == null || Target == null) return;
            var now = BodyFaceParts.DescribeBreast(Target.chaFile.custom.body);
            if (now != __state) Diag.Log($"Breast changed in {__instance.GetType().FullName} reload: {__state} -> {now}");
        }
    }
}
#endif
