// 程序化场景引导：不手写场景 YAML，运行时代码生成全部对象
// @trace MECH-010
using System.Collections.Generic;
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
            SpawnPickups();
            SpawnTargets();
            BuildLighting();
            SetupPlugins();

            Debug.Log("[PZ] 骨架生成完成：WASD 移动 / 左键射击 / R 换弹 / Shift 冲刺 / 空格跳 / E 交互");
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

            var health = player.AddComponent<HealthComponent>();
            health.teamId = 1;
            _playerHealths[1] = health; // 玩家固定 id=1，插件宿主按此解析
            var holder = player.AddComponent<EquipmentHolder>();
            holder.baseMoveSpeed = 5f;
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

            // 起手配一把手枪：验证射击 → 命中 → 扣血 → HUD 弹药变化全链路
            var wpn = camGo.AddComponent<WeaponController>();
            EquipmentDef pistol;
            if (EquipmentDef.TryGet("pistol", out pistol)) wpn.SetWeapon(pistol);

            var hud = player.AddComponent<PlayerHud>();
            hud.interactor = player.GetComponent<PlayerInteractor>();
            hud.health = health;
            hud.weapon = wpn;
            hud.equipment = holder;
        }

        private void SpawnPickups()
        {
            CreatePickup("medkit", new Vector3(-3.5f, 0.6f, 8f));
            CreatePickup("armor_light", new Vector3(3.5f, 0.6f, 14f));
            CreatePickup("rifle", new Vector3(-3.5f, 0.6f, 28f));
            CreatePickup("stim", new Vector3(3.5f, 0.6f, 34f));
        }

        private void CreatePickup(string defId, Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Pickup_" + defId;
            go.transform.SetParent(transform);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(0.4f, 0.4f, 0.4f);
            var mat = new Material(Shader.Find("Standard"));
            mat.color = defId == "armor_light" ? new Color(0.30f, 0.56f, 0.70f)
                      : defId == "medkit" ? new Color(0.82f, 0.30f, 0.30f)
                      : new Color(0.72f, 0.62f, 0.30f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var pk = go.AddComponent<PickupItem>();
            pk.defId = defId;
        }

        private int _nextTargetId = 2;

        private void SpawnTargets()
        {
            // 两堵靶墙，验证不同 hitbox 倍率（头部/躯干/四肢）
            CreateTarget("Target_A", new Vector3(0f, 1f, 26f));
            CreateTarget("Target_B", new Vector3(-2f, 1f, 40f));
        }

        private void CreateTarget(string name, Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.SetParent(transform);
            go.transform.position = pos;
            var hp = go.AddComponent<HealthComponent>();
            hp.maxHealth = 100f;
            hp.teamId = 2;
            hp.isAnomaly = false;
            _playerHealths[_nextTargetId++] = hp; // 靶子从 2 起编号
            var mat = new Material(Shader.Find("Standard"));
            mat.color = new Color(0.62f, 0.36f, 0.30f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private Pz.Game.Plugins.PluginRuntime _plugins;

        private void SetupPlugins()
        {
            var go = new GameObject("[PluginRuntime]");
            go.transform.SetParent(transform);
            var rt = go.AddComponent<Pz.Game.Plugins.PluginRuntime>();
            rt.Configure(
                () => rt.BuildSnapshots(),
                id => { HealthComponent hp; return _playerHealths.TryGetValue(id, out hp) ? hp : null; },
                msg => Debug.Log("[PZ 广播] " + msg));
            _plugins = rt;

            // 把场景里的生命组件注册进插件宿主（玩家 id=1，靶子顺延）
            foreach (var kv in _playerHealths) rt.RegisterPlayer(kv.Key, kv.Value);
            BridgeGameEvents();

            rt.LoadAll();
            Debug.Log("[PZ] 插件宿主就绪：加载 " + rt.ActiveCount + " 个，订阅 " + rt.SubscriptionCount + " 条");
            foreach (var d in rt.Diagnostics) Debug.Log("[PZ 插件] " + d);
        }

        private readonly Dictionary<int, HealthComponent> _playerHealths = new Dictionary<int, HealthComponent>();

        private void BridgeGameEvents()
        {
            if (_plugins == null || _plugins.Events == null) return;
            var bus = _plugins.Events;
            foreach (var kv in _playerHealths)
            {
                var id = kv.Key;
                var hp = kv.Value;
                hp.Damaged += (who, amount, cause) =>
                    bus.Emit(Pz.Api.GameEvents.PlayerDamaged,
                        new Pz.Api.DamageEvent(id, id, amount, cause));
                hp.Died += (who, cause) =>
                    bus.Emit(Pz.Api.GameEvents.PlayerDied, id);
            }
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
