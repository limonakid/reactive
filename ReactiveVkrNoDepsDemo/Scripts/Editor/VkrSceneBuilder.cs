#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ReactiveVkrNoDepsDemo.Editor
{
    public static class VkrSceneBuilder
    {
        [MenuItem("Tools/VKR/Создать красивую платформенную сцену без зависимостей")]
        public static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "ReactiveVkrPlatformerScene";

            CreateLight();
            var camera = CreateCamera();
            CreateSkyBackdrop();
            var ground = CreateGround();
            CreateDecor();
            var player = CreatePlayer();
            var bonus = CreateBonus();
            var damage = CreateDamageZone();
            var block = CreateDecorativeBlock();

            var controller = player.AddComponent<VkrDemoController>();
            controller.playerVisual = player.transform;
            controller.sceneCamera = camera;
            controller.bonusObject = bonus;
            controller.damageZoneObject = damage;
            controller.groundTransform = ground.transform;
            controller.decorativeBlock = block.transform;
            controller.groundY = 1f;
            controller.leftLimit = -10f;
            controller.rightLimit = 10f;

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog(
                "VKR",
                "Сцена создана. Сохрани ее в Assets/ReactiveVkrNoDepsDemo/Scenes и нажми Play. Логи будут в журнале, в Console и в файле Application.persistentDataPath/vkr_demo_log.txt.",
                "OK");
        }

        private static void CreateLight()
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1f, 0.96f, 0.9f);
            lightGo.transform.rotation = Quaternion.Euler(35f, -30f, 0f);

            RenderSettings.ambientLight = new Color(0.65f, 0.72f, 0.82f);
        }

        private static Camera CreateCamera()
        {
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 3.6f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.53f, 0.78f, 0.96f);
            cameraGo.transform.position = new Vector3(0f, 2.6f, -10f);
            cameraGo.transform.rotation = Quaternion.identity;
            return camera;
        }

        private static void CreateSkyBackdrop()
        {
            var backdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
            backdrop.name = "SkyBackdrop";
            backdrop.transform.position = new Vector3(0f, 2.5f, 8f);
            backdrop.transform.localScale = new Vector3(30f, 12f, 1f);
            backdrop.GetComponent<Renderer>().sharedMaterial.color = new Color(0.55f, 0.8f, 0.98f);
            Object.DestroyImmediate(backdrop.GetComponent<Collider>());
        }

        private static GameObject CreateGround()
        {
            var groundParent = new GameObject("Ground");
            for (int i = -11; i <= 11; i++)
            {
                var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tile.name = "Tile_" + i;
                tile.transform.SetParent(groundParent.transform);
                tile.transform.position = new Vector3(i, -0.5f, 0f);
                tile.transform.localScale = new Vector3(1f, 1f, 1f);
                tile.GetComponent<Renderer>().sharedMaterial.color = (i % 2 == 0)
                    ? new Color(0.34f, 0.76f, 0.29f)
                    : new Color(0.27f, 0.67f, 0.24f);
            }
            return groundParent;
        }

        private static void CreateDecor()
        {
            CreateCloud(-7f, 5f, 0.8f);
            CreateCloud(-2f, 4.4f, 0.65f);
            CreateCloud(5f, 5.2f, 0.9f);
            CreateBush(-6f, 0.15f, 0.7f);
            CreateBush(2.5f, 0.15f, 0.85f);
            CreateBush(9f, 0.15f, 0.7f);
        }

        private static GameObject CreatePlayer()
        {
            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.tag = "Player";
            player.transform.position = new Vector3(-9f, 1f, 0f);
            player.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            player.GetComponent<Renderer>().sharedMaterial.color = new Color(0.9f, 0.24f, 0.24f);

            var rb = player.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            return player;
        }

        private static GameObject CreateBonus()
        {
            var bonus = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bonus.name = "Bonus";
            bonus.transform.position = new Vector3(-1f, 1.8f, 0f);
            bonus.transform.localScale = new Vector3(0.45f, 0.08f, 0.45f);
            bonus.GetComponent<Renderer>().sharedMaterial.color = new Color(1f, 0.83f, 0.12f);
            var zone = bonus.AddComponent<VkrTriggerZone>();
            zone.Kind = TriggerKind.Bonus;
            zone.Value = 10;
            bonus.GetComponent<Collider>().isTrigger = true;
            return bonus;
        }

        private static GameObject CreateDamageZone()
        {
            var root = new GameObject("DamageZone");
            root.transform.position = new Vector3(5.2f, 0.3f, 0f);

            for (int i = -1; i <= 1; i++)
            {
                var spike = GameObject.CreatePrimitive(PrimitiveType.Cube);
                spike.name = "Spike_" + i;
                spike.transform.SetParent(root.transform);
                spike.transform.localPosition = new Vector3(i * 0.45f, 0f, 0f);
                spike.transform.localScale = new Vector3(0.35f, 0.6f, 0.6f);
                spike.GetComponent<Renderer>().sharedMaterial.color = new Color(0.75f, 0.2f, 0.2f);
            }

            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(1.6f, 0.8f, 1f);
            trigger.center = new Vector3(0f, 0.15f, 0f);

            var zoneScript = root.AddComponent<VkrTriggerZone>();
            zoneScript.Kind = TriggerKind.Damage;
            zoneScript.Value = 15;
            zoneScript.DisableAfterTrigger = false;
            return root;
        }

        private static GameObject CreateDecorativeBlock()
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "QuestionBlockLike";
            block.transform.position = new Vector3(8.5f, 2.5f, 0f);
            block.transform.localScale = new Vector3(1f, 1f, 1f);
            block.GetComponent<Renderer>().sharedMaterial.color = new Color(0.96f, 0.63f, 0.18f);
            Object.DestroyImmediate(block.GetComponent<Collider>());
            return block;
        }

        private static void CreateCloud(float x, float y, float scale)
        {
            var root = new GameObject("Cloud");
            root.transform.position = new Vector3(x, y, 4f);
            root.transform.localScale = Vector3.one * scale;
            CreateCloudPart(root.transform, new Vector3(-0.6f, 0f, 0f), new Vector3(1.1f, 0.7f, 0.7f));
            CreateCloudPart(root.transform, new Vector3(0f, 0.2f, 0f), new Vector3(1.2f, 0.9f, 0.7f));
            CreateCloudPart(root.transform, new Vector3(0.7f, 0f, 0f), new Vector3(1.0f, 0.7f, 0.7f));
        }

        private static void CreateCloudPart(Transform parent, Vector3 localPos, Vector3 localScale)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            part.transform.SetParent(parent);
            part.transform.localPosition = localPos;
            part.transform.localScale = localScale;
            part.GetComponent<Renderer>().sharedMaterial.color = Color.white;
            Object.DestroyImmediate(part.GetComponent<Collider>());
        }

        private static void CreateBush(float x, float y, float scale)
        {
            var root = new GameObject("Bush");
            root.transform.position = new Vector3(x, y, 1f);
            root.transform.localScale = Vector3.one * scale;
            CreateBushPart(root.transform, new Vector3(-0.5f, 0.1f, 0f), 0.7f);
            CreateBushPart(root.transform, new Vector3(0f, 0.2f, 0f), 0.95f);
            CreateBushPart(root.transform, new Vector3(0.55f, 0.08f, 0f), 0.75f);
        }

        private static void CreateBushPart(Transform parent, Vector3 localPos, float scale)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            part.transform.SetParent(parent);
            part.transform.localPosition = localPos;
            part.transform.localScale = new Vector3(scale, scale, 0.6f);
            part.GetComponent<Renderer>().sharedMaterial.color = new Color(0.22f, 0.65f, 0.2f);
            Object.DestroyImmediate(part.GetComponent<Collider>());
        }
    }
}
#endif
