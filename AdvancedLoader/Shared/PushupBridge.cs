using System;
using System.Linq;
using HarmonyLib;
using KKAPI.Chara;
#if HS2 || AI
using AIChara;
#endif

namespace AdvancedLoader
{
    // Pushup writes its base breasts on clothes changes before its own reload reads the loaded body (KK Studio reloads 2 frames late)
    internal static class PushupBridge
    {
        private static object Controller(ChaControl chaCtrl)
        {
            var registration = CharacterApi.RegisteredHandlers.FirstOrDefault(x => x.ExtendedDataId == OtherPlugins.PushupGUID);
            return registration?.Instances.FirstOrDefault(x => x.ChaControl == chaCtrl);
        }

        public static string Describe(ChaControl chaCtrl)
        {
            var controller = Controller(chaCtrl);
            if (controller == null) return "no Pushup";
            var t = Traverse.Create(controller);
            return $"Pushup base {Fields(Member(t, "BaseData"))}, loaded {Fields(Member(t, "LoadedBaseData"))}, " +
                   $"pushed {Fields(Member(t, "CurrentPushupData"))}, wearing {Member(t, "CurrentlyWearing")}";
        }

        private static string Fields(object data)
        {
            if (data == null) return "none";
            var t = Traverse.Create(data);
            return "[" + string.Join(", ", t.Properties().Concat(t.Fields()).Distinct().Take(14)
                .Select(x => x + "=" + Member(t, x)).ToArray()) + "]";
        }

        private static object Member(Traverse t, string name) => t.Property(name).PropertyExists() ? t.Property(name).GetValue() : t.Field(name).GetValue();

        public static void TakeLoadedBreasts(ChaControl chaCtrl)
        {
            var controller = Controller(chaCtrl);
            if (controller == null) return;
            var baseData = Traverse.Create(controller).Field("BaseData");
            var type = baseData.GetValue()?.GetType();
            if (type == null) return;
            baseData.SetValue(Activator.CreateInstance(type, chaCtrl.fileBody));
            Diag.Log("Pushup base set to the loaded breasts");
        }
    }
}
