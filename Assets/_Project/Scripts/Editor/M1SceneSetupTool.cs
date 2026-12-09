using System.IO;
using BizarreBrigade.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BizarreBrigade.Editor
{
    /// <summary>
    /// One-click Editor tool to generate free procedural 2D sprites, prefabs,
    /// and a fully wired M1 CombatArena scene.
    /// </summary>
    public static class M1SceneSetupTool
    {
        private const string SpriteDir = "Assets/_Project/Art/Sprites";
        private const string PrefabDir = "Assets/_Project/Prefabs";
        private const string ScenePath = "Assets/_Project/Scenes/CombatArena.unity";

        [MenuItem("BizarreBrigade/Setup M1 Arena Scene")]
        public static void SetupM1Scene()
        {
            EnsureFolder("Assets/_Project/Art");
            EnsureFolder(SpriteDir);
            EnsureFolder(PrefabDir);
            EnsureFolder("Assets/_Project/Scenes");

            Sprite heroSprite = CreateCircleSprite("Spr_Hero.png", 64, new Color(0.25f, 0.78f, 1f, 1f));
            Sprite enemySprite = CreateCircleSprite("Spr_Enemy.png", 56, new Color(1f, 0.32f, 0.32f, 1f));
            Sprite projSprite = CreateCircleSprite("Spr_Projectile.png", 24, new Color(1f, 0.92f, 0.3f, 1f));
            Sprite coinSprite = CreateCircleSprite("Spr_Coin.png", 28, new Color(1f, 0.8f, 0.1f, 1f));

            AssetDatabase.Refresh();

            EnemyAgent enemyPrefab = CreateOrUpdatePrefab<EnemyAgent>($"{PrefabDir}/Enemy.prefab", "Enemy", enemySprite);
            ProjectileAgent projPrefab = CreateOrUpdatePrefab<ProjectileAgent>($"{PrefabDir}/Projectile.prefab", "Projectile", projSprite);
            DropItem coinPrefab = CreateOrUpdatePrefab<DropItem>($"{PrefabDir}/Coin.prefab", "Coin", coinSprite);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var dirLight = GameObject.Find("Directional Light");
            if (dirLight != null) Object.DestroyImmediate(dirLight);

            if (Camera.main != null)
            {
                Camera.main.transform.position = new Vector3(0f, 0f, -10f);
                Camera.main.orthographic = true;
                Camera.main.orthographicSize = 5.5f;
                Camera.main.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1f);
            }

            // Player
            var playerGo = new GameObject("Player");
            var playerSr = playerGo.AddComponent<SpriteRenderer>();
            playerSr.sprite = heroSprite;
            playerSr.sortingOrder = 5;
            var player = playerGo.AddComponent<PlayerController>();

            // Managers
            var gmGo = new GameObject("GameManager");
            var gm = gmGo.AddComponent<GameManager>();
            var enemyMgr = gmGo.AddComponent<EnemyManager>();
            var projMgr = gmGo.AddComponent<ProjectileManager>();
            var dropMgr = gmGo.AddComponent<DropManager>();
            var qaConsole = gmGo.AddComponent<RuntimeQAConsole>();
            var errLogger = gmGo.AddComponent<ErrorLogger>();

            SetPrivateField(enemyMgr, "enemyPrefab", enemyPrefab);
            SetPrivateField(projMgr, "projectilePrefab", projPrefab);
            SetPrivateField(dropMgr, "coinPrefab", coinPrefab);

            SetPrivateField(gm, "player", player);
            SetPrivateField(gm, "enemyManager", enemyMgr);
            SetPrivateField(gm, "projectileManager", projMgr);
            SetPrivateField(gm, "dropManager", dropMgr);

            SetPrivateField(qaConsole, "gameManager", gm);
            SetPrivateField(qaConsole, "player", player);
            SetPrivateField(qaConsole, "enemyManager", enemyMgr);
            SetPrivateField(qaConsole, "dropManager", dropMgr);

            SetPrivateField(errLogger, "gameManager", gm);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[M1SceneSetupTool] M1 CombatArena scene & prefabs created! Press Play to test.");
        }

        private static Sprite CreateCircleSprite(string fileName, int size, Color color)
        {
            string assetPath = $"{SpriteDir}/{fileName}";
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.45f;
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center);
                    if (dist <= r)
                    {
                        float edge = Mathf.Clamp01(r - dist);
                        Color c = color;
                        c.a *= edge;
                        tex.SetPixel(x, y, c);
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 64f;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static T CreateOrUpdatePrefab<T>(string path, string name, Sprite sprite) where T : Component
        {
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            go.AddComponent<T>();
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            T assetComp = AssetDatabase.LoadAssetAtPath<T>(path);
            if (assetComp == null)
            {
                Debug.LogError($"[M1SceneSetupTool] Failed to load {typeof(T).Name} from {path}");
            }
            return assetComp;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string folderName = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var so = new SerializedObject((Object)target);
            var prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.objectReferenceValue = (Object)value;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty((Object)target);
            }
        }
    }
}
