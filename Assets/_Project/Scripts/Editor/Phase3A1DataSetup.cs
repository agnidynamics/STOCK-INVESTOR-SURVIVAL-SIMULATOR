using StockSim.Data;
using StockSim.Runtime.Session;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StockSim.Editor
{
    /// <summary>
    /// Creates/refreshes ShopCatalogDatabase.asset, applies default survival fields onto
    /// MarketBalanceConfig.asset (without altering SDD v1.2 values), and wires shopCatalogDatabase
    /// onto MarketSessionController in SampleScene.unity and 99_Sandbox_MarketUI.unity.
    /// </summary>
    public static class Phase3A1DataSetup
    {
        private const string BalanceAssetPath = "Assets/Data Sets/Other/MarketBalanceConfig.asset";
        private const string NewsAssetPath = "Assets/Data Sets/News/NewsDatabase.asset";
        private const string ShopAssetPath = "Assets/Data Sets/Other/ShopCatalogDatabase.asset";
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        private const string SandboxScenePath = "Assets/_Project/Scenes/99_Sandbox_MarketUI.unity";

        [MenuItem("StockSim/Phase 3A-1/Create Shop Catalog & Sync Config Assets")]
        public static void SetupAll()
        {
            CreateOrUpdateShopCatalog();
            SyncBalanceConfigSurvivalDefaults();
            SyncNewsDatabaseCatalysts();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ShopCatalogDatabase shopDb = AssetDatabase.LoadAssetAtPath<ShopCatalogDatabase>(ShopAssetPath);
            WireScene(SampleScenePath, shopDb);
            WireScene(SandboxScenePath, shopDb);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Phase3A1DataSetup] ShopCatalogDatabase, MarketBalanceConfig survival defaults, and scenes updated.");
        }

        private static ShopCatalogDatabase CreateOrUpdateShopCatalog()
        {
            ShopCatalogDatabase db = AssetDatabase.LoadAssetAtPath<ShopCatalogDatabase>(ShopAssetPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<ShopCatalogDatabase>();
                db.PopulateDemoStarterItems();
                AssetDatabase.CreateAsset(db, ShopAssetPath);
                Debug.Log($"[Phase3A1DataSetup] Created {ShopAssetPath} with {db.Items.Count} starter items.");
            }
            else if (db.Items.Count == 0)
            {
                db.PopulateDemoStarterItems();
                EditorUtility.SetDirty(db);
                Debug.Log($"[Phase3A1DataSetup] Populated {ShopAssetPath} with {db.Items.Count} starter items.");
            }
            return db;
        }

        private static void SyncBalanceConfigSurvivalDefaults()
        {
            MarketBalanceConfig cfg = AssetDatabase.LoadAssetAtPath<MarketBalanceConfig>(BalanceAssetPath);
            if (cfg == null)
            {
                Debug.LogError("[Phase3A1DataSetup] Missing MarketBalanceConfig at " + BalanceAssetPath);
                return;
            }

            cfg.ApplySurvivalDefaults();
            EditorUtility.SetDirty(cfg);
            Debug.Log("[Phase3A1DataSetup] Synced survival defaults onto MarketBalanceConfig.asset.");
        }

        private static void SyncNewsDatabaseCatalysts()
        {
            NewsDatabase newsDb = AssetDatabase.LoadAssetAtPath<NewsDatabase>(NewsAssetPath);
            if (newsDb == null)
            {
                Debug.LogError("[Phase3A1DataSetup] Missing NewsDatabase at " + NewsAssetPath);
                return;
            }

            newsDb.PopulateDefaultCatalystTemplates();
            newsDb.PopulateDefaultMacroNews();
            EditorUtility.SetDirty(newsDb);
            Debug.Log($"[Phase3A1DataSetup] Synced {newsDb.CatalystTemplates.Count} Layer B catalyst templates and {newsDb.MacroNews.Count} Macro Economy stories onto NewsDatabase.asset.");
        }

        private static void WireScene(string scenePath, ShopCatalogDatabase shopDb)
        {
            if (shopDb == null) return;
            Scene previousActive = SceneManager.GetActiveScene();
            string previousPath = previousActive.path;

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            // Reload after OpenScene so Unity 6000.7 keeps a valid persistent asset reference.
            ShopCatalogDatabase reloadedDb = AssetDatabase.LoadAssetAtPath<ShopCatalogDatabase>(ShopAssetPath) ?? shopDb;
            MarketSessionController ctrl = FindInScene<MarketSessionController>(scene);
            if (ctrl != null)
            {
                var so = new SerializedObject(ctrl);
                so.Update();
                SerializedProperty prop = so.FindProperty("shopCatalogDatabase");
                if (prop != null)
                {
                    prop.objectReferenceValue = reloadedDb;
                    so.ApplyModifiedProperties();
                    EditorUtility.SetDirty(ctrl);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    Debug.Log($"[Phase3A1DataSetup] Wired ShopCatalogDatabase in {scenePath}.");
                }
            }
            else
            {
                Debug.LogWarning($"[Phase3A1DataSetup] No MarketSessionController found in {scenePath}.");
            }

            if (!string.IsNullOrEmpty(previousPath) && previousPath != scenePath)
            {
                EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
            }
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T found = roots[i].GetComponentInChildren<T>(includeInactive: true);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }
    }
}
