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
    private int activation;

    private static void RefreshLanguage()
    {
        if (LocaleReady && activeManifest != null)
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
        LocaleReady = false;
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
            LocaleReady = false;
            int ticket = ++activation;
            int installed = patches.Install();
            StockRandom.Settings = settings;
            log?.Log($"Connected {installed} stock methods.");
            // ModHelper drains this queue in Update, after the game has started loading
            // its own locale. Never read SelectedLocale synchronously in the loader.
            ModHelper.RunOnMainThread(settings.Config.ModId, () =>
            {
                if (ticket != activation || StockRandom.Settings != settings)
                    return;
                WhenLocaleReady(() => ActivateLanguage(ticket));
            });
        }
        catch (Exception)
        {
            ++activation;
            if (StockRandom.Settings == settings)
                StockRandom.Settings = null;
            patches.Remove();
            throw;
        }
    }

    private void ActivateLanguage(int ticket)
    {
        if (ticket != activation || StockRandom.Settings != settings || manifest == null)
            return;

        LocaleReady = true;
        activeManifest = manifest;
        RefreshLanguage();
        log?.Log("Menu localization ready.");
        if (!localeRegistered && typeof(LocHelper).GetMethod(nameof(LocHelper.RefreshOnLocaleChange), new[] { typeof(Action) }) != null)
        {
            RegisterLanguageRefresh();
            localeRegistered = true;
        }
    }

    public void OnDisable()
    {
        ++activation;
        if (StockRandom.Settings == settings)
        {
            StockRandom.Settings = null;
            LocaleReady = false;
        }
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
