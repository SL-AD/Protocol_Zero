// 程序化场景引导：不手写场景 YAML，运行时代码生成全部对象
// @trace MECH-010
using UnityEngine;

namespace Pz.Game
{
    /// <summary>
    /// M1 最小可玩骨架：地面 + 三区 + 两扇权限门 + 两张卡 + 玩家。
    /// 挂在空场景的 GameRoot 上，由编辑器菜单 "PZ/生成主场景" 自动挂载。
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("布局")]
        public float zoneLength = 20f;
        public float zoneWidth = 12f;
        public float wallHeight = 4f;

        [Header("门禁")]
        [Tooltip("勾选后必须登录（或点离线进入）才生成世界；想在编辑器里直接调关卡可关掉")]
        public bool requireLogin = true;

        private Material _floorMat;
        private Material _wallMat;
        private Material _accentMat;
        private bool _built;

        private void Start()
        {
            // 登录页可能比本脚本先完成认证，也可能后完成，所以先查状态再订阅事件
            if (!requireLogin || AuthRuntime.State == AuthState.Authenticated || AuthRuntime.State == AuthState.Offline)
            {
                BeginWorld();
                return;
            }

            AuthRuntime.Changed += OnAuthChanged;
            Debug.Log("[PZ] 等待登录完成后再生成世界");
        }

        private void OnDestroy()
        {
            AuthRuntime.Changed -= OnAuthChanged;
        }

        private void OnAuthChanged()
        {
            if (AuthRuntime.State == AuthState.Authenticated || AuthRuntime.State == AuthState.Offline)
            {
                AuthRuntime.Changed -= OnAuthChanged;
                BeginWorld();
            }
        }

        private void BeginWorld()
        {
            if (_built) return;
            _built = true;

            Debug.Log("[PZ] GameBootstrap 启动，开始生成 M1 骨架（账号：" + AuthRuntime.AccountLabel + "）");

            _floorMat = MakeMat(new Color(0.29f, 0.31f, 0.33f));   // #4A4E54
            _wallMat = MakeMat(new Color(0.24f, 0.36f, 0.31f));    // #3E5C50
            _accentMat = MakeMat(new Color(0.77f, 0.38f, 0.18f));  // #C4622D

            BuildFloor();
            BuildZones();
            SpawnDoors();
            SpawnCards();
            SpawnPlayer();
            BuildLighting();

            Debug.Log("[PZ] 骨架生成完成：WASD 移动 / Shift 冲刺 / 空格跳 / E 交互");
        }

        private Material MakeMat(Color c)
        {
            var shader = Shader.Find("Standard");
            var m = new Material(shader);
            m.color = c;
            return m;
        }

        private GameObject Box(string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.transform.SetParent(transform);
            return go;
        }

        private void BuildFloor()
        {
            float totalZ = zoneLength * 3f;
            Box("Floor", new Vector3(0f, -0.5f, totalZ * 0.5f), new Vector3(zoneWidth + 2f, 1f, totalZ + 4f), _floorMat);
        }

        private void BuildZones()
        {
            float totalZ = zoneLength * 3f;
            float halfW = (zoneWidth + 2f) * 0.5f;

            // 两侧长墙
            Box("Wall_Left", new Vector3(-halfW, wallHeight * 0.5f, totalZ * 0.5f), new Vector3(0.5f, wallHeight, totalZ + 4f), _wallMat);
            Box("Wall_Right", new Vector3(halfW, wallHeight * 0.5f, totalZ * 0.5f), new Vector3(0.5f, wallHeight, totalZ + 4f), _wallMat);

            // 两端封口
            Box("Wall_End", new Vector3(0f, wallHeight * 0.5f, totalZ + 2f), new Vector3(zoneWidth + 2f, wallHeight, 0.5f), _wallMat);
            Box("Wall_Start", new Vector3(0f, wallHeight * 0.5f, -2f), new Vector3(zoneWidth + 2f, wallHeight, 0.5f), _wallMat);

            // 两道隔墙，中间留 2.4m 门洞
            for (var i = 1; i <= 2; i++)
            {
                var z = zoneLength * i;
                var segW = (zoneWidth + 2f - 2.4f) * 0.5f;
                var off = 1.2f + segW * 0.5f;
                Box("Divider_L_" + i, new Vector3(-off, wallHeight * 0.5f, z), new Vector3(segW, wallHeight, 0.5f), _wallMat);
                Box("Divider_R_" + i, new Vector3(off, wallHeight * 0.5f, z), new Vector3(segW, wallHeight, 0.5f), _wallMat);
            }

            // 逃生点（绿色标记柱）
            var exitMat = MakeMat(new Color(0.35f, 0.72f, 0.42f));
            Box("Exit_Marker", new Vector3(0f, 0.75f, totalZ - 1.5f), new Vector3(2f, 1.5f, 1f), exitMat);
        }

        private void SpawnDoors()
        {
            CreateDoor("HZ_GATE_A", zoneLength * 1f, 1);
            CreateDoor("EZ_GATE_B", zoneLength * 2f, 2);
        }

        private void CreateDoor(string id, float z, int level)
        {
            var root = new GameObject(id);
            root.transform.SetParent(transform);
            root.transform.position = new Vector3(0f, 0f, z);

            var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = "Leaf";
            leaf.transform.SetParent(root.transform);
            leaf.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            leaf.transform.localScale = new Vector3(2.3f, 3f, 0.35f);
            leaf.GetComponent<Renderer>().sharedMaterial = MakeMat(new Color(0.55f, 0.56f, 0.58f));

            var door = root.AddComponent<Door>();
            door.requiredLevel = level;
            door.leaf = leaf.transform;
            door.slideDistance = 2.4f;
            door.doorId = id;
        }

        private void SpawnCards()
        {
            CreateCard("Card_L1", new Vector3(-3.5f, 0.6f, zoneLength * 0.35f), 1);
            CreateCard("Card_L2", new Vector3(3.5f, 0.6f, zoneLength * 1.45f), 2);
        }

        private void CreateCard(string name, Vector3 pos, int level)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(transform);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(0.35f, 0.05f, 0.5f);
            go.GetComponent<Renderer>().sharedMaterial = MakeMat(level == 1 ? new Color(0.85f, 0.78f, 0.35f) : new Color(0.45f, 0.72f, 0.85f));
            var item = go.AddComponent<KeycardItem>();
            item.level = level;
        }

        private void SpawnPlayer()
        {
            var player = new GameObject("Player");
            player.transform.position = new Vector3(0f, 1.1f, 2f);

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            player.AddComponent<PlayerMotor>();
            player.AddComponent<PlayerInteractor>();

            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = CloudProfile.Loaded ? Mathf.Clamp(CloudProfile.Current.fov, 60f, 110f) : 70f;
            cam.nearClipPlane = 0.03f;
            camGo.AddComponent<AudioListener>();

            var hud = player.AddComponent<PlayerHud>();
            hud.interactor = player.GetComponent<PlayerInteractor>();
        }

        private void BuildLighting()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.55f;
            sun.color = new Color(0.85f, 0.88f, 0.95f);
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            for (var i = 0; i < 3; i++)
            {
                var lamp = new GameObject("Lamp_" + i).AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.range = 14f;
                lamp.intensity = 1.4f;
                lamp.color = new Color(0.95f, 0.93f, 0.86f);
                lamp.transform.position = new Vector3(0f, 3.2f, zoneLength * i + zoneLength * 0.5f);
            }
        }
    }
}
