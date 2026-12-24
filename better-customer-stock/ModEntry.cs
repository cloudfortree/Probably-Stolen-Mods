using System;
using System.Linq;
using static BetterCustomerStock.StockLanguage;

namespace BetterCustomerStock;

public sealed class ModEntry : IMod
{
    // LocHelper keeps its callbacks for the lifetime of the game. Register a single
    // static callback and release the active manifest when this mod is disabled.
    private static bool localeRegistered;
    private static ModManifest? activeManifest;

    private static void RefreshLanguage()
    {
        if (activeManifest != null)
            LocalizeManifest(activeManifest);
    }

    private StockPatches? patches;
    private StockSettings? settings;
    private ModLog? log;
    private ModManifest? manifest;
    private string manifestName = "";
    private string manifestDescription = "";

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void RegisterLanguageRefresh() => LocHelper.RefreshOnLocaleChange(RefreshLanguage);

    public void Init(ModManifest manifest)
    {
        this.manifest = manifest;
        manifestName = manifest.Name;
        manifestDescription = manifest.Description;
        LocalizeManifest(manifest);
        log = new ModLog(manifest);
        patches = new StockPatches("mod." + manifest.ID, log);
        var targets = patches.FindTargets(StockRules.Methods);
        settings = new StockSettings(ModHelper.GetConfig(manifest.ID), targets.Select(target => target.Rule));
    }

    public void OnEnable()
    {
        if (patches == null || settings == null || StockRandom.Settings == settings)
            return;

        try
        {
            if (!localeRegistered)
            {
                if (typeof(LocHelper).GetMethod(nameof(LocHelper.RefreshOnLocaleChange), new[] { typeof(Action) }) != null)
                    RegisterLanguageRefresh();
                localeRegistered = true;
            }
            activeManifest = manifest;
            RefreshLanguage();
            int installed = patches.Install();
            StockRandom.Settings = settings;
            log?.Log(Line("已接入 {0} 个供货方法。", "Connected {0} stock methods.", installed));
        }
        catch (Exception)
        {
            activeManifest = null;
            patches.Remove();
            throw;
        }
    }

    public void OnDisable()
    {
        if (StockRandom.Settings == settings)
            StockRandom.Settings = null;
        if (activeManifest == manifest)
            activeManifest = null;
        patches?.Remove();
        if (manifest != null)
        {
            manifest.Name = manifestName;
            manifest.Description = manifestDescription;
        }
    }
}
