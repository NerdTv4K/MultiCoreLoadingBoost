using System;
using ColossalFramework;
using ColossalFramework.Packaging;
using UnityEngine;

namespace Wczytywanie
{
    // Tylko dla dewelopera: autotest=<nazwa zapisu> w Wczytywanie.txt → po wejściu do menu gra sama wczytuje ten zapis
    // (jak przycisk „Wczytaj”), żeby mierzyć wczytywanie bez klikania. Bez wpisu w pliku nic nie robi. Niczego nie zapisuje.
    internal sealed class Autotest : MonoBehaviour
    {
        static bool zrobione;
        float czas;

        // Po wczytaniu (tylko diag): długie klatki przez 40 s, potem oś czasu jeszcze raz (z tym, co działo się już w grze).
        float poWcz = -1f; int dlugich;
        void PoWczytaniu()
        {
            var lm = Singleton<LoadingManager>.instance;
            if (!lm.m_loadingComplete) return;
            if (poWcz < 0f) { poWcz = 0f; return; }
            float dt = Time.unscaledDeltaTime; poWcz += dt;
            if (dt > 0.25f && dlugich++ < 30) Log.Info("po wczytaniu: klatka " + (dt * 1000f).ToString("0") + " ms w " + poWcz.ToString("0.0") + " s");
            if (poWcz > 40f) { if (Ustawienia.Diag) try { Profil.OsCzasu(); } catch { } Log.Info("po wczytaniu: koniec pomiaru"); Destroy(gameObject); }
        }

        internal static void Utworz()
        {
            if (string.IsNullOrEmpty(Ustawienia.Autotest) || zrobione) return;
            var go = new GameObject("WczytywanieAutotest");
            DontDestroyOnLoad(go);
            go.AddComponent<Autotest>();
        }

        void Update()
        {
            if (zrobione) { PoWczytaniu(); return; }
            if (!Singleton<LoadingManager>.exists || Singleton<LoadingManager>.instance.m_currentlyLoading) return;
            if (!UnityEngine.SceneManagement.SceneManager.GetSceneByName("MainMenu").isLoaded) return;   // menu wczytywane jako scena dodatkowa
            czas += Time.unscaledDeltaTime;
            if (czas < 8f) return;
            zrobione = true;
            try
            {
                string szukana = Ustawienia.Autotest.Trim(), spis = "";
                foreach (Package.Asset a in PackageManager.FilterAssets(UserAssetType.SaveGameMetaData))
                {
                    if (a == null || !a.isEnabled) continue;
                    var meta = a.Instantiate<SaveGameMetaData>();
                    if (meta == null) continue;
                    string nazwa = a.package != null ? a.package.packageName : a.name;
                    if (spis.Length < 600) spis += nazwa + " / " + meta.cityName + "; ";
                    if (!string.Equals(nazwa, szukana, StringComparison.OrdinalIgnoreCase) && !string.Equals(a.name, szukana, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(meta.cityName, szukana, StringComparison.OrdinalIgnoreCase)) continue;
                    var sim = new SimulationMetaData { m_CityName = meta.cityName, m_updateMode = SimulationManager.UpdateMode.LoadGame };
                    if (a.package != null && a.package.GetPublishedFileID() != ColossalFramework.PlatformServices.PublishedFileId.invalid)
                        sim.m_disableAchievements = SimulationMetaData.MetaBool.True;
                    if (meta.mapThemeRef != null)
                    {
                        var motyw = PackageManager.FindAssetByName(meta.mapThemeRef, UserAssetType.MapThemeMetaData);
                        if (motyw != null) { sim.m_MapThemeMetaData = motyw.Instantiate<MapThemeMetaData>(); sim.m_MapThemeMetaData.SetSelfRef(motyw); }
                    }
                    Log.Info("autotest: wczytuję „" + nazwa + "” (" + meta.cityName + ")");
                    Singleton<LoadingManager>.instance.LoadLevel(meta.assetRef, "Game", "InGame", sim);
                    return;
                }
                Log.Info("autotest: nie znaleziono zapisu „" + szukana + "”. Dostępne: " + spis);
            }
            catch (Exception e) { Log.Info("autotest: " + e); }
        }
    }
}
