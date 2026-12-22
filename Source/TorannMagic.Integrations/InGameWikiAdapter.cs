using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace TorannMagic.Integrations
{
    // Optional zero-dependency integration with Epicguru's In-game wiki (co.uk.epicguru.ingamewiki).
    // Registers the A RimWorld of Magic Mod instance via reflection so its Wiki/<Language>/*.txt
    // external pages load automatically without a hard reference to InGameWiki.dll.
    public static class InGameWikiAdapter
    {
        public const string PackageId = "co.uk.epicguru.ingamewiki";
        private static bool initialized;

        public static bool IsActive => ModsConfig.IsActive(PackageId);

        public static void TryInitialize()
        {
            if (initialized || !IsActive) return;
            initialized = true;
            try
            {
                Type modWikiType = AccessTools.TypeByName("InGameWiki.ModWiki");
                if (modWikiType == null)
                {
                    Log.Warning("[RWoM Integrations] In-game wiki detected, but InGameWiki.ModWiki type was not found.");
                    return;
                }

                MethodInfo createMethod = modWikiType
                    .GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m =>
                    {
                        if (m.Name != "Create") return false;
                        ParameterInfo[] ps = m.GetParameters();
                        return ps.Length >= 1 && typeof(Mod).IsAssignableFrom(ps[0].ParameterType);
                    });

                if (createMethod == null)
                {
                    Log.Warning("[RWoM Integrations] In-game wiki detected, but ModWiki.Create(Mod, ...) overload was not found.");
                    return;
                }

                RegisterModWiki(createMethod, "Torann.ARimworldOfMagic", "TorannMagic.TorannMagicMod", "A RimWorld of Magic: Aetheric", warnIfMissing: true);
                RegisterModWiki(createMethod, "huginn.rwom.aetherappliances", "TorannMagic.AetherAppliances.AetherAppliancesMod", "RWoM: Aether Appliances", warnIfMissing: false);
                RegisterModWiki(createMethod, "huginn.rwom.aetherrealms", "TorannMagic.AetherRealms.AetherRealmsMod", "RWoM: Aether Realms", warnIfMissing: false);
            }
            catch (Exception ex)
            {
                Log.Warning($"[RWoM Integrations] In-game wiki registration failed: {ex.Message}");
            }
        }

        private static void RegisterModWiki(MethodInfo createMethod, string packageId, string typeFullName, string wikiTitle, bool warnIfMissing)
        {
            if (!ModsConfig.IsActive(packageId)) return;

            Mod modHandle = LoadedModManager.ModHandles.FirstOrDefault(m =>
                string.Equals(m?.Content?.PackageId, packageId, StringComparison.OrdinalIgnoreCase)
                || m?.GetType().FullName == typeFullName);

            if (modHandle == null)
            {
                if (warnIfMissing)
                    Log.Warning($"[RWoM Integrations] Could not locate {packageId} Mod handle for In-game wiki registration.");
                return;
            }

            ParameterInfo[] parameters = createMethod.GetParameters();
            object[] args = new object[parameters.Length];
            args[0] = modHandle;
            for (int i = 1; i < parameters.Length; i++)
                args[i] = parameters[i].HasDefaultValue ? parameters[i].DefaultValue : null;

            object wiki = createMethod.Invoke(null, args);
            if (wiki == null) return;

            PropertyInfo titleProp = wiki.GetType().GetProperty("WikiTitle", BindingFlags.Public | BindingFlags.Instance);
            FieldInfo titleField = wiki.GetType().GetField("WikiTitle", BindingFlags.Public | BindingFlags.Instance);
            if (titleProp != null && titleProp.CanWrite)
                titleProp.SetValue(wiki, wikiTitle);
            else if (titleField != null)
                titleField.SetValue(wiki, wikiTitle);

            Log.Message($"[RWoM Integrations] Registered external wiki pages for {wikiTitle} with In-game wiki.");
        }
    }
}
