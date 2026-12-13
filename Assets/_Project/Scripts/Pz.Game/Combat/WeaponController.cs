// 武器控制：射线射击、弹匣/备弹、射速、后坐力（仅视觉），命中判定交给 HealthComponent
// @trace NUM-001
using UnityEngine;

namespace Pz.Game
{
    [RequireComponent(typeof(Camera))]
    public sealed class WeaponController : MonoBehaviour
    {
        public EquipmentDef def;
        public int ammoInMag;
        public int ammoReserve = 90;
        public float recoilKick = 2f;

        public int AmmoInMag => ammoInMag;
        public int AmmoReserve => ammoReserve;
        public bool IsReloading => _reloadUntil > 0f;

        private Camera _cam;
        private float _nextFire;
        private float _reloadUntil;
        private float _recoil;
        private bool _triggerHeld;
        private HealthComponent _ownerHealth;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _ownerHealth = GetComponentInParent<HealthComponent>();
            if (def != null) ammoInMag = def.magazine;
        }

        public void SetWeapon(EquipmentDef weapon)
        {
            def = weapon;
            ammoInMag = weapon != null ? weapon.magazine : 0;
            _nextFire = 0f;
            _reloadUntil = 0f;
        }

        private void Update()
        {
            if (def == null) return;

            if (_reloadUntil > 0f && Time.time >= _reloadUntil) FinishReload();
            _recoil = Mathf.MoveTowards(_recoil, 0f, Time.deltaTime * 6f);

            if (_ownerHealth != null && _ownerHealth.Stunned) return;

            var down = Input.GetMouseButtonDown(0);
            var held = Input.GetMouseButton(0);
            if (down) _triggerHeld = true;
            if (!held) _triggerHeld = false;

            var wantsFire = def.automatic ? held : down;
            if (wantsFire) TryFire();

            if (Input.GetKeyDown(KeyCode.R)) StartReload();
        }

        /// <summary>提供给相机做后坐力偏转（度）。</summary>
        public float RecoilPitch() { return _recoil; }

        private void TryFire()
        {
            if (Time.time < _nextFire || _reloadUntil > 0f) return;
            if (ammoInMag <= 0)
            {
                StartReload();
                return;
            }

            ammoInMag--;
            _nextFire = Time.time + Mathf.Max(0.02f, def.fireInterval);
            _recoil = Mathf.Min(8f, _recoil + recoilKick);

            if (_cam == null) return;
            var ray = new Ray(_cam.transform.position, _cam.transform.forward);
            if (!Physics.Raycast(ray, out var hit, def.maxRange)) return;

            var hp = hit.collider.GetComponentInParent<HealthComponent>();
            if (hp == null || hp == _ownerHealth || !hp.Alive) return;

            var zone = ZoneFromHeight(hit.collider, hit.point);
            var headMult = def.headMult > 0f ? def.headMult : CombatMath.HumanHeadMultiplier;
            var damage = def.baseDamage;
            if (zone == HitZone.Head) damage *= headMult / CombatMath.HumanHeadMultiplier;
            hp.TakeDamage(damage, zone, hit.distance, def.falloffStart, def.maxRange, def.id);
        }

        private static HitZone ZoneFromHeight(Collider col, Vector3 point)
        {
            var bounds = col.bounds;
            var h = Mathf.Clamp01((point.y - bounds.min.y) / Mathf.Max(0.01f, bounds.size.y));
            if (h >= 0.82f) return HitZone.Head;
            if (h <= 0.34f) return HitZone.Limb;
            return HitZone.Torso;
        }

        private void StartReload()
        {
            if (_reloadUntil > 0f || ammoReserve <= 0 || ammoInMag >= def.magazine) return;
            _reloadUntil = Time.time + 1.6f;
            Debug.Log("[PZ] 换弹中…");
        }

        private void FinishReload()
        {
            _reloadUntil = 0f;
            var need = def.magazine - ammoInMag;
            var take = Mathf.Min(need, ammoReserve);
            ammoInMag += take;
            ammoReserve -= take;
            Debug.Log("[PZ] 换弹完成 " + ammoInMag + "/" + ammoReserve);
        }

        public void AddAmmo(int amount)
        {
            ammoReserve += Mathf.Max(0, amount);
        }
    }
}
