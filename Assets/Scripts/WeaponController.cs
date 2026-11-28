using System;
using System.Collections.Generic;
using UnityEngine;

namespace LiminalEscape
{
    public sealed class WeaponController : MonoBehaviour
    {
        public Camera view;
        public int weapon;
        public int handgunClip = 12, shotgunClip = 6;
        public GameObject handgunView, shotgunView;
        public float cooldown;
        public Light muzzle;
        public Vector3 handgunIdle = new Vector3(.34f, -.29f, .65f);
        public Vector3 shotgunIdle = new Vector3(.38f, -.34f, .85f);
        public Vector3 handgunAim = new Vector3(0f, -.16f, .52f);
        public Vector3 shotgunAim = new Vector3(0f, -.18f, .72f);

        float recoil;
        float hitMarkerUntil;
        public bool HitMarkerActive => Time.time < hitMarkerUntil;

        void Start()
        {
            if (!view) view = GetComponentInChildren<Camera>();
            bool importedHandgun = handgunView;
            bool importedShotgun = shotgunView;
            // Existing scenes created before the weapon prefabs were wired still get a usable view model.
            if (!handgunView) handgunView = FallbackWeapon("Handgun View", handgunIdle, false);
            if (!shotgunView) shotgunView = FallbackWeapon("Shotgun View", shotgunIdle, true);
            AlignViewModel(handgunView, importedHandgun);
            AlignViewModel(shotgunView, importedShotgun);
            handgunView.transform.localPosition = handgunIdle;
            shotgunView.transform.localPosition = shotgunIdle;
            shotgunView.SetActive(false);
        }

        void AlignViewModel(GameObject model, bool imported)
        {
            model.transform.localRotation = Quaternion.identity;
            if (!imported) return;
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            // Imported packs disagree about their forward axis. Put the longest horizontal
            // axis along camera forward so the barrel does not run across the screen.
            if (bounds.size.x > bounds.size.z)
                model.transform.localRotation = Quaternion.Euler(0, -90, 0);
        }

        GameObject FallbackWeapon(string name, Vector3 position, bool shotgun)
        {
            var root = new GameObject(name);
            root.transform.SetParent(view.transform, false);
            root.transform.localPosition = position;
            var metal = new Material(Shader.Find("Standard"));
            metal.color = new Color(.11f, .12f, .13f);
            Part(root.transform, "Receiver", new Vector3(0, 0, .12f), shotgun ? new Vector3(.11f, .1f, .42f) : new Vector3(.09f, .11f, .22f), metal);
            Part(root.transform, "Barrel", new Vector3(0, .015f, shotgun ? .48f : .30f), shotgun ? new Vector3(.055f, .055f, .42f) : new Vector3(.035f, .035f, .22f), metal);
            Part(root.transform, "Grip", new Vector3(0, -.10f, .04f), new Vector3(.075f, .20f, .09f), metal);
            Part(root.transform, "Front sight", new Vector3(0, .07f, shotgun ? .65f : .39f), new Vector3(.025f, .03f, .025f), metal);
            return root;
        }

        static void Part(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            Destroy(part.GetComponent<Collider>());
        }

        void Update()
        {
            if (GameState.Instance.health <= 0 || Time.timeScale == 0) return;
            if (Input.GetKeyDown(KeyCode.Alpha1)) weapon = 0;
            if (Input.GetKeyDown(KeyCode.Alpha2) && GameState.Instance.shotgunUnlocked) weapon = 1;
            if (Input.mouseScrollDelta.y != 0 && GameState.Instance.shotgunUnlocked) weapon = 1 - weapon;
            if (handgunView) handgunView.SetActive(weapon == 0);
            if (shotgunView) shotgunView.SetActive(weapon == 1 && GameState.Instance.shotgunUnlocked);
            bool aiming = Input.GetMouseButton(1);
            recoil = Mathf.MoveTowards(recoil, 0, Time.deltaTime * 2f);
            if (handgunView) handgunView.transform.localPosition = Vector3.Lerp(handgunView.transform.localPosition,
                (aiming ? handgunAim : handgunIdle) + Vector3.back * recoil, Time.deltaTime * 12f);
            if (shotgunView) shotgunView.transform.localPosition = Vector3.Lerp(shotgunView.transform.localPosition,
                (aiming ? shotgunAim : shotgunIdle) + Vector3.back * recoil, Time.deltaTime * 12f);
            if (Input.GetKeyDown(KeyCode.R)) Reload();
            cooldown -= Time.deltaTime;
            if (muzzle) muzzle.enabled = cooldown > (weapon == 0 ? .42f : .85f);
            if (Input.GetMouseButtonDown(0) && cooldown <= 0 && (weapon == 0 ? handgunClip : shotgunClip) > 0) Fire();
        }

        void Reload()
        {
            var s = GameState.Instance;
            if (weapon == 0) { int n = Mathf.Min(12 - handgunClip, s.handgunAmmo); handgunClip += n; s.handgunAmmo -= n; }
            else { int n = Mathf.Min(6 - shotgunClip, s.shotgunAmmo); shotgunClip += n; s.shotgunAmmo -= n; }
        }

        void Fire()
        {
            bool shot = weapon == 1;
            if (shot) shotgunClip--; else handgunClip--;
            cooldown = shot ? .9f : .45f;
            recoil = shot ? .13f : .065f;
            int pellets = shot ? 8 : 1;
            var damagedEnemies = new HashSet<int>();

            for (int i = 0; i < pellets; i++)
            {
                Vector3 direction = (view.transform.forward + (shot ? UnityEngine.Random.insideUnitSphere * (Input.GetMouseButton(1) ? .035f : .09f) : Vector3.zero)).normalized;
                var hits = Physics.RaycastAll(view.transform.position, direction, shot ? 22f : 50f, ~0, QueryTriggerInteraction.Collide);
                if (hits.Length == 0) continue;
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                foreach (var hit in hits)
                {
                    if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;

                    var target = hit.collider.GetComponentInParent<MannequinTarget>();
                    if (target && !target.IsDead)
                    {
                        if (damagedEnemies.Add(target.GetInstanceID()))
                            target.Hit(shot ? 35f : 30f, direction);
                        hitMarkerUntil = Time.time + .18f;
                        break;
                    }

                    var enemy = hit.collider.GetComponentInParent<EnemyPatrolChase>();
                    if (enemy && !enemy.IsDead)
                    {
                        if (damagedEnemies.Add(enemy.GetInstanceID()))
                        {
                            var b = hit.collider.bounds;
                            bool headshot = hit.point.y >= b.min.y + b.size.y * .70f;
                            enemy.TakeShot(headshot, shot, direction);
                        }
                        hitMarkerUntil = Time.time + .18f;
                        break;
                    }

                    var clown = hit.collider.GetComponentInParent<ClownWeepingStalker>();
                    if (clown && !clown.IsDead)
                    {
                        if (damagedEnemies.Add(clown.GetInstanceID()))
                        {
                            var b = hit.collider.bounds;
                            bool headshot = hit.point.y >= b.min.y + b.size.y * .72f;
                            clown.TakeShot(headshot, shot, direction);
                        }
                        hitMarkerUntil = Time.time + .18f;
                        break;
                    }

                    if (!hit.collider.isTrigger) break;
                }
            }
        }
    }
}
