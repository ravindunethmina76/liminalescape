using System;
using System.Collections.Generic;
using UnityEngine;

namespace LiminalEscape
{
    [DefaultExecutionOrder(-100)]
    public sealed class InfiniteChunkStreamer : MonoBehaviour
    {
        public int level;
        public const float Size = 20f;
        public Transform player;
        public GameObject[] props;
        public Texture2D[] propTextures;
        public GameObject doorPrefab, enemyPrefab, bandagePrefab, pillsPrefab;
        public GameObject[] enemyVariants;
        public RuntimeAnimatorController humanoidEnemyController;
        public RuntimeAnimatorController clownEnemyController;
        public RuntimeAnimatorController dummyEnemyController;
        public Texture2D floorTexture, wallTexture, ceilingTexture;

        readonly Dictionary<Vector2Int, GameObject> active = new Dictionary<Vector2Int, GameObject>();
        readonly List<Vector2Int> expired = new List<Vector2Int>(9);
        readonly List<Vector2> doorClearances = new List<Vector2>(16);

        static Material schoolFloor, hotelFloor, graveyardFloor, schoolWall, schoolWainscot, hotelWall, ceiling;
        static Material lamp, deadLamp, redLamp, fence, trim, stainBlood, stainGrime;
        static Material deadWood, graveStone, darkSoil, lootMatBattery, lootMatAmmo, lootMatKey;
        static readonly Dictionary<Texture2D, Material> graveyardPropMaterials = new Dictionary<Texture2D, Material>();
        static Material missingGraveyardMaterial;

        static Material GraveyardPropMaterial(Texture2D texture)
        {
            if (!texture) return MakeMat(ref missingGraveyardMaterial, new Color(.28f, .30f, .28f), .04f);
            if (graveyardPropMaterials.TryGetValue(texture, out var material) && material) return material;
            material = new Material(Shader.Find("Standard"));
            material.color = new Color(.62f, .64f, .61f);
            material.mainTexture = texture;
            material.SetFloat("_Glossiness", .04f);
            graveyardPropMaterials[texture] = material;
            return material;
        }

        bool doorMetricsReady;
        float cachedDoorWidth = 1.85f;
        const float DoorHeight = 2.55f;

        static Material MakeMat(ref Material cache, Color color, float smoothness = .15f)
        {
            if (!cache)
            {
                cache = new Material(Shader.Find("Standard"));
                cache.color = color;
                if (cache.HasProperty("_Glossiness")) cache.SetFloat("_Glossiness", smoothness);
            }
            return cache;
        }

        static float TileNoise(float u, float v, float frequency)
        {
            float a = Mathf.Lerp(Mathf.PerlinNoise(u * frequency, v * frequency),
                Mathf.PerlinNoise((u - 1f) * frequency, v * frequency), u);
            float b = Mathf.Lerp(Mathf.PerlinNoise(u * frequency, (v - 1f) * frequency),
                Mathf.PerlinNoise((u - 1f) * frequency, (v - 1f) * frequency), u);
            return Mathf.Lerp(a, b, v);
        }

        static Material SchoolFloor => MakeMat(ref schoolFloor, new Color(.30f, .34f, .35f), .12f);
        static Material HotelFloor => MakeMat(ref hotelFloor, new Color(.28f, .20f, .17f), .08f);
        static Material GraveyardFloor
        {
            get
            {
                if (!graveyardFloor)
                {
                    graveyardFloor = MakeMat(ref graveyardFloor, Color.white, .01f);
                    var soil = new Texture2D(128, 128, TextureFormat.RGB24, false);
                    soil.name = "Graveyard soil";
                    soil.wrapMode = TextureWrapMode.Repeat;
                    soil.filterMode = FilterMode.Bilinear;
                    for (int y = 0; y < 128; y++)
                    for (int x = 0; x < 128; x++)
                    {
                        float broad = TileNoise(x / 128f, y / 128f, 2.7f);
                        float fine = TileNoise(x / 128f, y / 128f, 13f);
                        float shade = Mathf.Lerp(.72f, 1.15f, broad) * Mathf.Lerp(.91f, 1.09f, fine);
                        soil.SetPixel(x, y, new Color(.10f, .105f, .075f) * shade);
                    }
                    soil.Apply();
                    graveyardFloor.mainTexture = soil;
                    graveyardFloor.mainTextureScale = new Vector2(2f, 2f);
                }
                return graveyardFloor;
            }
        }
        static Material SchoolWall => MakeMat(ref schoolWall, new Color(.72f, .73f, .68f), .08f);
        static Material SchoolWainscot => MakeMat(ref schoolWainscot, new Color(.27f, .34f, .30f), .06f);
        static Material HotelWall => MakeMat(ref hotelWall, new Color(.34f, .27f, .22f), .08f);
        static Material Ceiling => MakeMat(ref ceiling, new Color(.28f, .28f, .26f), .05f);
        static Material Lamp => MakeMat(ref lamp, new Color(.9f, .86f, .64f), .4f);
        static Material DeadLamp => MakeMat(ref deadLamp, new Color(.08f, .08f, .08f), .2f);
        static Material RedLamp => MakeMat(ref redLamp, new Color(.75f, .1f, .08f), .3f);
        static Material Fence => MakeMat(ref fence, new Color(.04f, .04f, .045f), .25f);
        static Material DoorTrim => MakeMat(ref trim, new Color(.14f, .11f, .09f), .15f);
        static Material BloodStain => MakeMat(ref stainBlood, new Color(.16f, .01f, .015f), .35f);
        static Material GrimeStain => MakeMat(ref stainGrime, new Color(.07f, .07f, .06f), .05f);
        static Material DeadWood => MakeMat(ref deadWood, new Color(.10f, .08f, .06f), .04f);
        static Material GraveStoneMat => MakeMat(ref graveStone, new Color(.16f, .17f, .16f), .08f);
        static Material DarkSoilMat => MakeMat(ref darkSoil, new Color(.07f, .05f, .04f), .02f);

        Material WallMat => level == 1 ? SchoolWall : level == 2 ? HotelWall : GraveStoneMat;

        static GameObject Cube(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (material == schoolWall && scale.y > 2.5f)
            {
                var lowerPaint = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lowerPaint.name = "Painted lower wall";
                lowerPaint.transform.SetParent(go.transform, false);
                lowerPaint.transform.localPosition = new Vector3(0f, -.5f + .58f / scale.y, 0f);
                lowerPaint.transform.localScale = new Vector3(1.006f, 1.16f / scale.y, 1.04f);
                lowerPaint.GetComponent<Renderer>().sharedMaterial = SchoolWainscot;
                lowerPaint.GetComponent<Collider>().enabled = false;
            }
            return go;
        }

        void EnsureDoorMetrics()
        {
            if (doorMetricsReady) return;
            doorMetricsReady = true;
            cachedDoorWidth = 1.85f;
            if (!doorPrefab) return;

            var probe = Instantiate(doorPrefab, Vector3.zero, Quaternion.identity);
            var renderers = probe.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                if (b.size.y > .001f && b.size.x > .001f)
                {
                    float uniform = DoorHeight / b.size.y;
                    cachedDoorWidth = Mathf.Clamp(b.size.x * uniform, 1.8f, 2f);
                }
            }
            Destroy(probe);
        }

        void Doorway(Transform root, Vector3 position, bool alongX, bool ownsDoor, float wallSpan = 20f, bool spawnDoor = true, float initialAjarAngle = 0f, bool allowLocked = false, string keyId = null, string keySymbol = null)
        {
            doorClearances.Add(new Vector2(position.x, position.z));
            EnsureDoorMetrics();
            float w = cachedDoorWidth;
            float halfDoor = w * .5f;
            float halfWall = wallSpan * .5f;
            float jambWidth = Mathf.Max(.05f, halfWall - halfDoor);
            float jambCenterX = halfDoor + jambWidth * .5f;
            float lintelHeight = 3.625f - DoorHeight;

            // The neighboring chunk owns this shared wall and door. Do not leave
            // a temporary second frame or collider over the same passage.
            if (!ownsDoor) return;

            var frame = new GameObject("Doorway");
            frame.transform.position = Vector3.zero;
            frame.transform.rotation = Quaternion.identity;

            Cube(frame.transform, "Left jamb", new Vector3(-jambCenterX, 1.8125f, 0f), new Vector3(jambWidth, 3.625f, .5f), WallMat);
            Cube(frame.transform, "Right jamb", new Vector3(jambCenterX, 1.8125f, 0f), new Vector3(jambWidth, 3.625f, .5f), WallMat);
            Cube(frame.transform, "Lintel", new Vector3(0f, DoorHeight + lintelHeight * .5f, 0f), new Vector3(w, lintelHeight, .5f), WallMat);

            Cube(frame.transform, "Casing left", new Vector3(-halfDoor - .025f, DoorHeight * .5f, 0f), new Vector3(.07f, DoorHeight + .04f, .35f), DoorTrim);
            Cube(frame.transform, "Casing right", new Vector3(halfDoor + .025f, DoorHeight * .5f, 0f), new Vector3(.07f, DoorHeight + .04f, .35f), DoorTrim);
            Cube(frame.transform, "Casing top", new Vector3(0f, DoorHeight + .025f, 0f), new Vector3(w + .12f, .07f, .35f), DoorTrim);

            if (spawnDoor)
            {
                var hinge = new GameObject("Hinge");
                hinge.transform.SetParent(frame.transform, false);
                hinge.transform.localPosition = new Vector3(-halfDoor, 0f, 0f);
                hinge.transform.localRotation = Quaternion.identity;
                hinge.transform.localScale = Vector3.one;

                var leaf = Cube(hinge.transform, "Door", new Vector3(halfDoor, DoorHeight * .5f, 0f), new Vector3(w + .02f, DoorHeight + .02f, .08f), DoorTrim);

                if (doorPrefab)
                {
                    leaf.GetComponent<Renderer>().enabled = false;
                    var visual = Instantiate(doorPrefab, hinge.transform);
                    visual.name = "Wooden door";
                    visual.transform.localPosition = Vector3.zero;
                    visual.transform.localRotation = Quaternion.identity;
                    // The hidden door leaf owns collision; imported mesh colliders can protrude past it.
                    foreach (var extraCollider in visual.GetComponentsInChildren<Collider>(true)) extraCollider.enabled = false;

                    var renderers = visual.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length > 0)
                    {
                        var bounds = renderers[0].bounds;
                        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

                        if (bounds.size.y > .001f)
                        {
                            float uniformScale = (DoorHeight + .01f) / bounds.size.y;
                            visual.transform.localScale *= uniformScale;

                            bounds = renderers[0].bounds;
                            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

                            float xFit = (w + .02f) / Mathf.Max(.001f, bounds.size.x);
                            if (Mathf.Abs(xFit - 1f) > .02f)
                            {
                                visual.transform.localScale = Vector3.Scale(visual.transform.localScale, new Vector3(xFit, 1f, 1f));
                                bounds = renderers[0].bounds;
                                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                            }

                            Vector3 desiredCenter = new Vector3(0f, DoorHeight * .5f, 0f);
                            visual.transform.position += desiredCenter - bounds.center;
                        }
                    }
                }

                var door = leaf.AddComponent<LockableDoor>();
                door.leaf = hinge.transform;
                door.keyId = keyId;
                door.keySymbol = keySymbol;
                var interactionTarget = new GameObject("Door interaction target");
                interactionTarget.transform.SetParent(leaf.transform, false);
                var interactionCollider = interactionTarget.AddComponent<BoxCollider>();
                interactionCollider.size = new Vector3(1f, 1f, 4f);
                interactionCollider.isTrigger = true;
                if (allowLocked)
                {
                    door.locked = !GameState.Instance || !GameState.Instance.openedKeyDoors.Contains(keyId);
                    door.requiresKey = door.locked;
                    for (int side = 0; side < 2; side++)
                    {
                        var plaque = new GameObject("Key symbol " + keySymbol);
                        plaque.transform.SetParent(hinge.transform, false);
                        plaque.transform.localPosition = new Vector3(-.13f, 1.55f, side == 0 ? .12f : -.12f);
                        plaque.transform.localRotation = Quaternion.Euler(0f, side == 0 ? 0f : 180f, 0f);
                        var text = plaque.AddComponent<TextMesh>();
                        text.text = keySymbol;
                        text.characterSize = .065f;
                        text.fontSize = 32;
                        text.color = new Color(.38f, .31f, .18f);
                        plaque.AddComponent<NearbySymbol>().revealDistance = 2.2f;
                    }
                }
                else if (Mathf.Abs(initialAjarAngle) > 1f)
                {
                    door.SetInitialOpen(initialAjarAngle);
                }
            }

            frame.transform.SetParent(root, false);
            frame.transform.localPosition = position;
            frame.transform.localRotation = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
        }

        void Update()
        {
            if (!player) return;
            // Wait for the start screen selection before creating enemies.
            if (active.Count == 0 && Time.timeScale == 0f) return;
            var center = new Vector2Int(Mathf.FloorToInt(player.position.x / Size), Mathf.FloorToInt(player.position.z / Size));
            int buildsRemaining = 3;
            if (!active.ContainsKey(center))
            {
                active[center] = Build(center);
                buildsRemaining--;
            }
            // Prepare the room across a doorway while the player is still inside this room.
            // This prevents new wall and prop colliders appearing around the controller at the seam.
            float localX = player.position.x - center.x * Size;
            float localZ = player.position.z - center.y * Size;
            int aheadX = localX < 5f ? -1 : localX > Size - 5f ? 1 : 0;
            int aheadZ = localZ < 5f ? -1 : localZ > Size - 5f ? 1 : 0;
            if (aheadX != 0) BuildAhead(center + new Vector2Int(aheadX, 0), ref buildsRemaining);
            if (aheadZ != 0) BuildAhead(center + new Vector2Int(0, aheadZ), ref buildsRemaining);
            // Crossing a corner can enter the diagonal room in one step. Build it
            // before the controller reaches the seam so its colliders never spawn
            // around the player and trigger a large overlap-recovery push.
            if (aheadX != 0 && aheadZ != 0)
                BuildAhead(center + new Vector2Int(aheadX, aheadZ), ref buildsRemaining);
            for (int distance = 1; distance <= 2 && buildsRemaining > 0; distance++)
                for (int x = -1; x <= 1 && buildsRemaining > 0; x++)
                    for (int z = -1; z <= 1 && buildsRemaining > 0; z++)
                {
                    if (Mathf.Abs(x) + Mathf.Abs(z) != distance) continue;
                    var key = center + new Vector2Int(x, z);
                    if (!active.ContainsKey(key))
                    {
                        active[key] = Build(key);
                        buildsRemaining--;
                    }
                }

            expired.Clear();
            foreach (var pair in active)
                if (Mathf.Abs(pair.Key.x - center.x) > 1 || Mathf.Abs(pair.Key.y - center.y) > 1)
                    expired.Add(pair.Key);

            foreach (var key in expired)
            {
                Destroy(active[key]);
                active.Remove(key);
            }
        }

        void BuildAhead(Vector2Int key, ref int buildsRemaining)
        {
            if (buildsRemaining <= 0 || active.ContainsKey(key)) return;
            active[key] = Build(key);
            buildsRemaining--;
        }

        static Vector2 RotateLocal(Vector2 p, int quarterTurns)
        {
            switch (quarterTurns & 3)
            {
                case 1: return new Vector2(20f - p.y, p.x);
                case 2: return new Vector2(20f - p.x, 20f - p.y);
                case 3: return new Vector2(p.y, 20f - p.x);
                default: return p;
            }
        }

        GameObject ThemedProp(int theme, int role, System.Random rng)
        {
            string[][] school =
            {
                new[] { "table", "chair", "board", "chair", "locker", "table", "chair", "board" },
                new[] { "table", "chair", "locker", "chair", "board", "table", "chair", "locker" },
                new[] { "rack", "table", "chair", "rack", "board", "locker", "chair", "table" }
            };
            string[][] hotel =
            {
                new[] { "bed", "bedside", "wardrobe", "dresser", "bedside", "mirror", "chair", "desk" },
                new[] { "sofa", "coffeetable", "chair", "rack", "mirror", "sofa", "chair", "coathanger" },
                new[] { "minifridge", "rack", "coathanger", "dresser", "chair", "rack", "light", "wardrobe" }
            };
            string[] graveyard = { "gravestone", "gravestone", "croix", "gravestone", "gravestone", "croix" };
            string[] palette = level == 1 ? school[theme % school.Length]
                : level == 2 ? hotel[theme % hotel.Length] : graveyard;
            string token = palette[role % palette.Length];
            var matches = new List<GameObject>();
            foreach (var prop in props)
            {
                if (level == 3 && prop && prop.name == "gravestone_2") continue;
                if (prop && (token == "bed"
                    ? prop.name.ToLowerInvariant().Contains("singlebed") || prop.name.ToLowerInvariant().Contains("doublebed")
                    : prop.name.ToLowerInvariant().Contains(token))) matches.Add(prop);
            }
            return matches.Count > 0 ? matches[rng.Next(matches.Count)] : props[rng.Next(props.Length)];
        }

        void DecorateSurface(Transform root, GameObject furniture, int theme, System.Random rng)
        {
            string name = furniture.name.ToLowerInvariant();
            string token = null;
            if (level == 1 && (name.Contains("table") || name.Contains("desk")))
                token = theme == 1 ? "computer" : theme == 2 ? "book" : rng.NextDouble() < .35 ? "projector" : "book";
            else if (level == 2 && name.Contains("bedside")) token = "bedsidelight";
            if (token == null) return;

            GameObject artwork = null;
            foreach (var candidate in props)
                if (candidate && candidate.name.ToLowerInvariant().Contains(token)) { artwork = candidate; break; }
            if (!artwork) return;
            var surface = furniture.GetComponentsInChildren<Renderer>();
            if (surface.Length == 0) return;
            var top = surface[0].bounds;
            foreach (var renderer in surface) top.Encapsulate(renderer.bounds);

            var detail = Instantiate(artwork, root);
            detail.name = artwork.name + " on " + furniture.name;
            detail.transform.position = new Vector3(top.center.x, top.max.y + .02f, top.center.z);
            detail.transform.rotation = furniture.transform.rotation;
            var parts = detail.GetComponentsInChildren<Renderer>();
            if (parts.Length == 0) { detail.SetActive(false); Destroy(detail); return; }
            var bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            if (bounds.size.y > .001f) detail.transform.localScale *= Mathf.Clamp(.34f / bounds.size.y, .01f, 100f);
            bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            detail.transform.position += new Vector3(top.center.x - bounds.center.x, top.max.y + .02f - bounds.min.y,
                top.center.z - bounds.center.z);
            foreach (var col in detail.GetComponentsInChildren<Collider>()) col.enabled = false;
        }

        void AddWall(Transform parent, Vector2 p, float lenX, float lenZ, float yawDeg, int rot, float height = 3.625f, float tiltDeg = 0f, Material overrideMat = null)
        {
            Vector2 rp = RotateLocal(p, rot);
            float w = (rot % 2 == 0) ? lenX : lenZ;
            float d = (rot % 2 == 0) ? lenZ : lenX;
            var wall = Cube(parent, "Interior wall", new Vector3(rp.x, height * .5f, rp.y),
                new Vector3(Mathf.Max(.5f, w), height, Mathf.Max(.5f, d)), overrideMat ? overrideMat : WallMat);
            if (Mathf.Abs(yawDeg) > .01f || Mathf.Abs(tiltDeg) > .01f)
                wall.transform.localRotation = Quaternion.Euler(tiltDeg, yawDeg, 0f);
        }

        void AddInteriorDoorWall(Transform parent, Vector2 center, float span, bool alongX, int rot, System.Random rng, bool allowKeyLock = false, string keyId = null, string keySymbol = null)
        {
            Vector2 rp = RotateLocal(center, rot);
            bool finalAlongX = (rot % 2 == 0) ? alongX : !alongX;
            bool spawnDoor = true;
            bool locked = allowKeyLock && !string.IsNullOrEmpty(keyId);
            float ajar = !locked && rng.NextDouble() < .45 ? (rng.Next(2) == 0 ? 95f : -95f) : 0f;
            Doorway(parent, new Vector3(rp.x, 0f, rp.y), finalAlongX, true, span, spawnDoor,
                locked ? 0f : ajar, locked, keyId, keySymbol);
        }

        void BuildInteriorLayout(Transform root, Vector2Int key, System.Random rng)
        {
            if (key == Vector2Int.zero)
            {
                Cube(root, "Corner partition NW", new Vector3(3.2f, 1.8125f, 15.8f), new Vector3(.28f, 3.625f, 5.2f), WallMat);
                Cube(root, "Corner partition SE", new Vector3(16.6f, 1.8125f, 3.8f), new Vector3(4.2f, 3.625f, .28f), WallMat);
                var crooked = Cube(root, "Tilted divider", new Vector3(4.2f, 1.8125f, 4.2f), new Vector3(3.8f, 3.625f, .28f), WallMat);
                crooked.transform.localRotation = Quaternion.Euler(0f, 32f, 0f);
                return;
            }

            bool sunRoom = level < 3 && key == new Vector2Int(1, 0);
            bool moonRoom = level < 3 && key == new Vector2Int(0, 1);
            int archetype = sunRoom || moonRoom ? 4 : rng.Next(7);
            int rot = rng.Next(4);

            switch (archetype)
            {
                case 0: // 4-chamber classrooms / hotel suites with interior doors
                {
                    float sx = rng.Next(2) == 0 ? 7.5f : 12.5f;
                    float sz = rng.Next(2) == 0 ? 8.2f : 12.2f;
                    AddInteriorDoorWall(root, new Vector2(sx, sz * .5f), sz, false, rot, rng);
                    AddInteriorDoorWall(root, new Vector2(sx, sz + (20f - sz) * .5f), 20f - sz, false, rot, rng);
                    AddInteriorDoorWall(root, new Vector2(sx * .5f, sz), sx, true, rot, rng);
                    AddInteriorDoorWall(root, new Vector2(sx + (20f - sx) * .5f, sz), 20f - sx, true, rot, rng);
                    break;
                }
                case 1: // Winding S-corridor / zig-zag maze
                {
                    AddWall(root, new Vector2(6.8f, 6.8f), 13.6f, .28f, 0f, rot);
                    AddInteriorDoorWall(root, new Vector2(10f, 10.8f), 12f, true, rot, rng);
                    AddWall(root, new Vector2(17.8f, 10.8f), 4.4f, .28f, 0f, rot);
                    AddWall(root, new Vector2(13.2f, 14.8f), 13.6f, .28f, 0f, rot);
                    break;
                }
                case 2: // Central isolation room with wrap-around dark corridor
                {
                    AddWall(root, new Vector2(10f, 6.6f), 7.4f, .28f, 0f, rot);
                    AddWall(root, new Vector2(10f, 13.4f), 7.4f, .28f, 0f, rot);
                    AddInteriorDoorWall(root, new Vector2(6.3f, 10f), 6.8f, false, rot, rng);
                    AddInteriorDoorWall(root, new Vector2(13.7f, 10f), 6.8f, false, rot, rng);
                    AddWall(root, new Vector2(3.2f, 16.5f), .28f, 3.6f, 15f, rot);
                    AddWall(root, new Vector2(16.8f, 3.5f), .28f, 3.6f, -15f, rot);
                    break;
                }
                case 3: // Asymmetric pillar hall + angled partitions
                {
                    Vector2[] pillars =
                    {
                        new Vector2(5.2f, 6.2f), new Vector2(14.6f, 5.8f),
                        new Vector2(6.0f, 14.4f), new Vector2(14.8f, 14.2f),
                        new Vector2(10.2f, 10.6f)
                    };
                    foreach (var p in pillars)
                    {
                        Vector2 jitter = new Vector2((float)(rng.NextDouble() - .5) * 1.1f, (float)(rng.NextDouble() - .5) * 1.1f);
                        AddWall(root, p + jitter, .95f, .95f, (float)(rng.NextDouble() * 20 - 10), rot);
                    }
                    AddWall(root, new Vector2(4.2f, 10.2f), 4.8f, .28f, 26f, rot);
                    AddWall(root, new Vector2(15.6f, 9.6f), 4.8f, .28f, -28f, rot);
                    break;
                }
                case 4: // Locked/ajar side closets + diagonal barricade
                {
                    AddWall(root, new Vector2(3.2f, 6.2f), 6.4f, .28f, 0f, rot);
                    AddInteriorDoorWall(root, new Vector2(6.4f, 3.1f), 6.2f, false, rot, rng,
                        sunRoom || moonRoom, sunRoom ? level + ":sun" : moonRoom ? level + ":moon" : null,
                        sunRoom ? "◆" : moonRoom ? "▲" : null);
                    AddWall(root, new Vector2(16.8f, 13.8f), 6.4f, .28f, 0f, rot);
                    AddInteriorDoorWall(root, new Vector2(13.6f, 16.9f), 6.2f, false, rot, rng, true);
                    AddWall(root, new Vector2(10f, 10.5f), 5.6f, .3f, rng.Next(2) == 0 ? 34f : -34f, rot);
                    break;
                }
                case 5: // Hotel / school double corridor
                {
                    AddInteriorDoorWall(root, new Vector2(6.2f, 10f), 13.6f, false, rot, rng);
                    AddInteriorDoorWall(root, new Vector2(13.8f, 10f), 13.6f, false, rot, rng);
                    AddWall(root, new Vector2(6.2f, 2.2f), .28f, 2.0f, 0f, rot);
                    AddWall(root, new Vector2(13.8f, 17.8f), .28f, 2.0f, 0f, rot);
                    AddInteriorDoorWall(root, new Vector2(10f, 11.2f), 7.6f, true, rot, rng);
                    break;
                }
                default: // Chaotic ruined/tilted partitions
                {
                    AddWall(root, new Vector2(4.8f, 7.6f), 5.8f, .28f, -18f, rot);
                    AddWall(root, new Vector2(15.2f, 12.6f), 5.8f, .28f, 22f, rot);
                    AddWall(root, new Vector2(14.8f, 5.6f), .28f, 4.4f, 14f, rot);
                    AddWall(root, new Vector2(5.2f, 14.6f), .28f, 4.4f, -16f, rot);
                    AddWall(root, new Vector2(10.5f, 10.4f), 2.8f, .28f, 40f, rot, 2.1f, 22f);
                    break;
                }
            }
        }

        void BuildGraveyardEnvironment(Transform root, Vector2Int key, System.Random rng)
        {
            // Scene distance fog provides the graveyard haze without opaque particle billboards.

            // Twisted dead trees (1-2 per chunk, avoiding center spawn in chunk 0,0)
            int treeCount = key == Vector2Int.zero ? 1 : rng.Next(1, 3);
            for (int t = 0; t < treeCount; t++)
            {
                Vector2 pos = new Vector2(2.5f + (float)rng.NextDouble() * 15f, 2.5f + (float)rng.NextDouble() * 15f);
                if (IsReservedClearance(key, pos)) continue;
                if ((root.TransformPoint(new Vector3(pos.x, 0f, pos.y)) - player.position).sqrMagnitude < 4f * 4f) continue;
                BuildDeadTree(root, new Vector3(pos.x, 0f, pos.y), rng);
            }

            // Freshly dug open graves (1-2 per chunk)
            int graveCount = rng.Next(1, 3);
            for (int g = 0; g < graveCount; g++)
            {
                Vector2 pos = new Vector2(3f + (float)rng.NextDouble() * 14f, 3f + (float)rng.NextDouble() * 14f);
                if (IsReservedClearance(key, pos)) continue;
                if ((root.TransformPoint(new Vector3(pos.x, 0f, pos.y)) - player.position).sqrMagnitude < 4f * 4f) continue;
                var grave = new GameObject("Open Grave");
                grave.transform.SetParent(root, false);
                grave.transform.localPosition = new Vector3(pos.x, 0f, pos.y);
                grave.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                // Raised dirt mound beside the grave
                var mound = Cube(grave.transform, "Dirt mound", new Vector3(.95f, .16f, 0f), new Vector3(.85f, .32f, 2.1f), DarkSoilMat);
                mound.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
                // Dark grave hole slab
                var pit = Cube(grave.transform, "Grave pit", new Vector3(0f, .02f, 0f), new Vector3(1.05f, .04f, 2.15f), Fence);
                pit.GetComponent<Collider>().enabled = false;
                // Crooked wooden grave marker
                Cube(grave.transform, "Marker post", new Vector3(0f, .55f, -1.25f), new Vector3(.08f, 1.15f, .08f), DeadWood)
                    .transform.localRotation = Quaternion.Euler(8f, 0f, (float)(rng.NextDouble() * 16 - 8));
                Cube(grave.transform, "Marker arm", new Vector3(0f, .82f, -1.25f), new Vector3(.45f, .07f, .07f), DeadWood);
            }

            // Keep the burial ground open so gravestones and trees define the silhouette.
        }

        void BuildDeadTree(Transform root, Vector3 pos, System.Random rng)
        {
            var tree = new GameObject("Dead Tree");
            tree.transform.SetParent(root, false);
            tree.transform.localPosition = pos;
            float yaw = (float)rng.NextDouble() * 360f;
            tree.transform.localRotation = Quaternion.Euler((float)(rng.NextDouble() * 8 - 4), yaw, (float)(rng.NextDouble() * 8 - 4));

            float h = 3.8f + (float)rng.NextDouble() * 1.8f;
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, h * .5f, 0f);
            trunk.transform.localScale = new Vector3(.34f, h * .5f, .34f);
            trunk.GetComponent<Renderer>().sharedMaterial = DeadWood;

            for (int b = 0; b < 4; b++)
            {
                var branch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                branch.name = "Branch";
                branch.transform.SetParent(tree.transform, false);
                float bh = 1.2f + (float)rng.NextDouble() * 1.0f;
                branch.transform.localPosition = new Vector3(0f, h * (.55f + b * .1f), 0f);
                branch.transform.localRotation = Quaternion.Euler(35f + rng.Next(30), b * 90f + rng.Next(45), 0f);
                branch.transform.localScale = new Vector3(.12f, bh * .5f, .12f);
                branch.transform.Translate(0f, bh * .45f, 0f, Space.Self);
                branch.GetComponent<Renderer>().sharedMaterial = DeadWood;
                Destroy(branch.GetComponent<Collider>());
            }
        }

        void CreateLightSwitch(
            Transform root,
            Vector3 localPos,
            Quaternion localRot,
            List<Light> lights,
            List<Renderer> panels,
            List<FlickeringLight> flickers,
            bool startOn)
        {
            var rootObj = new GameObject("Light Switch");
            rootObj.transform.SetParent(root, false);
            rootObj.transform.localPosition = localPos;
            rootObj.transform.localRotation = localRot;

            var hitBox = rootObj.AddComponent<BoxCollider>();
            hitBox.center = new Vector3(0f, 0f, .02f);
            hitBox.size = new Vector3(.36f, .44f, .28f);

            var plate = Cube(rootObj.transform, "Plate", Vector3.zero, new Vector3(.14f, .22f, .025f), DoorTrim);
            Destroy(plate.GetComponent<Collider>());

            var pivot = new GameObject("Paddle Pivot");
            pivot.transform.SetParent(rootObj.transform, false);
            pivot.transform.localPosition = new Vector3(0f, -.01f, .016f);

            var paddle = Cube(pivot.transform, "Paddle", new Vector3(0f, 0f, .015f), new Vector3(.042f, .072f, .035f), Lamp);
            Destroy(paddle.GetComponent<Collider>());

            var led = Cube(rootObj.transform, "Switch LED", new Vector3(0f, .068f, .015f), new Vector3(.024f, .024f, .018f), RedLamp);
            Destroy(led.GetComponent<Collider>());
            var ledLight = led.AddComponent<Light>();
            ledLight.type = LightType.Point;
            ledLight.range = .75f;
            ledLight.intensity = .14f;

            var sw = rootObj.AddComponent<RoomLightSwitch>();
            sw.togglePaddle = pivot.transform;
            sw.indicatorRenderer = led.GetComponent<Renderer>();
            sw.indicatorLight = ledLight;
            sw.Configure(lights, panels, flickers, Lamp, DeadLamp, startOn);
        }

        void BuildLighting(Transform root, Vector2Int key, System.Random rng)
        {
            if (level >= 3)
            {
                if (key != Vector2Int.zero && rng.NextDouble() < .35)
                {
                    var post = Cube(root, "Eerie lantern", new Vector3(4f + (float)rng.NextDouble() * 12f, 1.3f, 4f + (float)rng.NextDouble() * 12f), new Vector3(.14f, .22f, .14f), RedLamp);
                    post.GetComponent<Collider>().enabled = false;
                    var l = post.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.range = 6.5f;
                    l.intensity = .45f;
                    l.color = rng.NextDouble() < .45 ? new Color(.35f, .55f, .85f) : new Color(.9f, .52f, .18f);
                    var fl = post.AddComponent<FlickeringLight>();
                    fl.targetLight = l;
                    fl.fixtureRenderer = post.GetComponent<Renderer>();
                    fl.baseIntensity = l.intensity;
                    fl.onEmission = l.color;
                }
                return;
            }

            bool startsDimLit = key == Vector2Int.zero || rng.NextDouble() < .26;
            bool hasSwitch = key == Vector2Int.zero || (!startsDimLit && rng.NextDouble() < .55);

            var switchLights = new List<Light>();
            var switchPanels = new List<Renderer>();
            var switchFlickers = new List<FlickeringLight>();

            int litIndex = key == Vector2Int.zero ? 1 : rng.Next(4);

            for (int i = 0; i < 4; i++)
            {
                bool crooked = rng.NextDouble() < .35;
                Vector3 panelPos = new Vector3(5f + (i % 2) * 10f, crooked ? 3.36f : 3.45f, 5f + (i / 2) * 10f);

                bool wiredToSwitch = hasSwitch && i != 3;
                bool activeAtStart = startsDimLit && i == litIndex;
                bool redEmergency = activeAtStart && !hasSwitch && key != Vector2Int.zero && rng.NextDouble() < .30;

                var panel = Cube(root, (activeAtStart ? "Fluorescent panel" : "Dead ceiling panel"),
                    panelPos, new Vector3(2.2f, .05f, .6f),
                    !activeAtStart ? DeadLamp : redEmergency ? RedLamp : Lamp);
                panel.GetComponent<Collider>().enabled = false;
                if (crooked) panel.transform.localRotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 14 - 7), (float)(rng.NextDouble() * 10 - 5));

                if (activeAtStart || wiredToSwitch)
                {
                    var light = panel.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.range = wiredToSwitch ? 8.5f : (redEmergency ? 6.5f : 6.0f);
                    light.intensity = wiredToSwitch
                        ? (level == 1 ? .74f : .65f)
                        : (redEmergency ? .38f : (level == 1 ? .36f : .34f));
                    light.color = redEmergency
                        ? new Color(.85f, .14f, .10f)
                        : (level == 1 ? new Color(.78f, .86f, .95f) : new Color(.95f, .76f, .46f));
                    light.enabled = activeAtStart;

                    var flicker = panel.AddComponent<FlickeringLight>();
                    flicker.targetLight = light;
                    flicker.fixtureRenderer = panel.GetComponent<Renderer>();
                    flicker.baseIntensity = light.intensity;
                    flicker.flickerSpeed = redEmergency ? 4.5f : 11f;
                    flicker.blackoutChance = wiredToSwitch ? .04f : (key == Vector2Int.zero ? .04f : .18f);
                    flicker.onEmission = light.color;
                    flicker.enabled = activeAtStart;

                    if (wiredToSwitch)
                    {
                        switchLights.Add(light);
                        switchPanels.Add(panel.GetComponent<Renderer>());
                        switchFlickers.Add(flicker);
                    }
                }
            }

            if (hasSwitch)
            {
                EnsureDoorMetrics();
                float switchX = 10f - cachedDoorWidth * .5f - .38f;
                CreateLightSwitch(root, new Vector3(switchX, 1.32f, 19.825f), Quaternion.Euler(0f, 180f, 0f),
                    switchLights, switchPanels, switchFlickers, startsDimLit);
            }
        }

        void BuildStains(Transform root, Vector2Int key, System.Random rng)
        {
            int count = key == Vector2Int.zero ? 2 : rng.Next(1, 5);
            for (int i = 0; i < count; i++)
            {
                var stain = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stain.name = "Floor stain";
                stain.transform.SetParent(root, false);
                float sx = 1.5f + (float)rng.NextDouble() * 17f;
                float sz = 1.5f + (float)rng.NextDouble() * 17f;
                float radius = .55f + (float)rng.NextDouble() * 1.45f;
                stain.transform.localPosition = new Vector3(sx, .006f, sz);
                stain.transform.localScale = new Vector3(radius, .004f, radius * (.7f + (float)rng.NextDouble() * .6f));
                stain.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                stain.GetComponent<Renderer>().sharedMaterial = rng.NextDouble() < .45 ? BloodStain : GrimeStain;
                Destroy(stain.GetComponent<Collider>());
            }
        }

        void SpawnChunkLoot(Transform root, Vector2Int key, System.Random rng)
        {
            if (key == Vector2Int.zero || !GameState.Instance) return;
            string lootId = $"loot:{level}:{key.x},{key.y}";
            if (GameState.Instance.collected.Contains(lootId)) return;
            if (rng.NextDouble() > .48) return;

            Vector2 p = new Vector2(3f + (float)rng.NextDouble() * 14f, 3f + (float)rng.NextDouble() * 14f);
            if (IsReservedClearance(key, p)) return;

            double roll = rng.NextDouble();
            PickupKind kind;
            string title;
            Material mat;

            if (roll < .26)
            {
                kind = PickupKind.Battery;
                title = "Flashlight Battery";
                mat = MakeMat(ref lootMatBattery, new Color(.2f, .75f, .95f), .5f);
            }
            else if (roll < .58)
            {
                kind = PickupKind.HandgunAmmo;
                title = "Handgun Ammo";
                mat = MakeMat(ref lootMatAmmo, new Color(.85f, .62f, .18f), .4f);
            }
            else if (roll < .76)
            {
                kind = level == 1 ? PickupKind.HandgunAmmo : PickupKind.ShotgunAmmo;
                title = level == 1 ? "Handgun Ammo" : "Shotgun Shells";
                mat = MakeMat(ref lootMatAmmo, new Color(.85f, .25f, .15f), .4f);
            }
            else if (roll < .88)
            {
                kind = rng.Next(2) == 0 ? PickupKind.Pills : PickupKind.Bandage;
                title = kind == PickupKind.Pills ? "Pills" : "Bandage";
                mat = MakeMat(ref stainBlood, new Color(.75f, .22f, .25f), .3f);
            }
            else
            {
                kind = PickupKind.Key;
                title = "Room Key";
                mat = MakeMat(ref lootMatKey, new Color(.95f, .86f, .35f), .7f);
            }

            var pickupArt = kind == PickupKind.Bandage ? bandagePrefab : kind == PickupKind.Pills ? pillsPrefab : null;
            var item = pickupArt ? Instantiate(pickupArt) : GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = title;
            item.transform.SetParent(root, false);
            item.transform.localPosition = new Vector3(p.x, .2f, p.y);
            if (pickupArt)
            {
                var renderers = item.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                    if (bounds.size.y > .001f) item.transform.localScale *= .45f / bounds.size.y;
                }
                if (!item.GetComponentInChildren<Collider>()) item.AddComponent<SphereCollider>();
            }
            else
            {
                item.transform.localScale = kind == PickupKind.Key ? new Vector3(.22f, .1f, .34f) : new Vector3(.32f, .24f, .32f);
                item.GetComponent<Renderer>().sharedMaterial = mat;
            }

            var glint = item.AddComponent<Light>();
            glint.type = LightType.Point;
            glint.range = 2.2f;
            glint.intensity = .35f;
            glint.color = mat.color;

            var wp = item.AddComponent<WorldPickup>();
            wp.kind = kind;
            wp.displayName = title;
            wp.itemId = lootId;
        }

        static bool IsReservedClearance(Vector2Int key, Vector2 p)
        {
            if (Vector2.Distance(p, new Vector2(10f, 0f)) < 2.6f) return true;
            if (Vector2.Distance(p, new Vector2(10f, 20f)) < 2.6f) return true;
            if (Vector2.Distance(p, new Vector2(0f, 10f)) < 2.6f) return true;
            if (Vector2.Distance(p, new Vector2(20f, 10f)) < 2.6f) return true;
            if (Vector2.Distance(p, new Vector2(10f, 5f)) < 1.8f) return true;
            if (key == Vector2Int.zero && p.x > 6f && p.x < 14f && p.y > 6f && p.y < 19f) return true;
            return false;
        }

        GameObject Build(Vector2Int key)
        {
            doorClearances.Clear();
            var root = new GameObject("Chunk " + key.x + "," + key.y);
            root.transform.position = new Vector3(key.x * Size, 0f, key.y * Size);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Ground";
            floor.transform.SetParent(root.transform, false);
            floor.transform.localPosition = new Vector3(10f, -.25f, 10f);
            floor.transform.localScale = new Vector3(20f, .5f, 20f);
            floor.GetComponent<Renderer>().sharedMaterial = level == 1 ? SchoolFloor : level == 2 ? HotelFloor : GraveyardFloor;
            if (floorTexture) floor.GetComponent<Renderer>().sharedMaterial.mainTexture = floorTexture;
            if (wallTexture && level < 3)
            {
                (level == 1 ? SchoolWall : HotelWall).mainTexture = wallTexture;
                if (level == 1) SchoolWainscot.mainTexture = wallTexture;
            }
            if (ceilingTexture && level == 2) Ceiling.mainTexture = ceilingTexture;

            int seedBias = GameState.Instance ? GameState.Instance.retrySeed : 0;
            var layoutRng = new System.Random((key.x * 92821) ^ (key.y * 68917) ^ (level * 4999) ^ seedBias);

            if (level < 3)
            {
                Doorway(root.transform, new Vector3(10f, 0f, 0f), true, false);
                Doorway(root.transform, new Vector3(10f, 0f, 20f), true, true, 20f, true,
                    layoutRng.NextDouble() < .4f ? (layoutRng.Next(2) == 0 ? 95f : -95f) : 0f);
                Doorway(root.transform, new Vector3(0f, 0f, 10f), false, false);
                Doorway(root.transform, new Vector3(20f, 0f, 10f), false, true, 20f, true,
                    layoutRng.NextDouble() < .4f ? (layoutRng.Next(2) == 0 ? 95f : -95f) : 0f);

                Cube(root.transform, "Solid ceiling", new Vector3(10f, 3.55f, 10f), new Vector3(20f, .15f, 20f), Ceiling);
                BuildLighting(root.transform, key, layoutRng);
                BuildInteriorLayout(root.transform, key, layoutRng);
            }
            else
            {
                BuildLighting(root.transform, key, layoutRng);
                BuildGraveyardEnvironment(root.transform, key, layoutRng);
            }

            if (level < 3) BuildStains(root.transform, key, layoutRng);
            SpawnChunkLoot(root.transform, key, layoutRng);

            if (props != null && props.Length > 0)
            {
                var rng = new System.Random((key.x * 73856093) ^ (key.y * 19349663) ^ level ^ seedBias);
                var usedGravestones = new HashSet<GameObject>();
                // A loose five-by-five pattern fills each chamber without stacking props.
                const int cells = 5;
                for (int cell = 0; cell < cells * cells; cell++)
                {
                    if (rng.NextDouble() < (level == 3 ? .22 : .4)) continue;
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        int roomX = cell % cells < 2 ? 0 : 1;
                        int roomZ = cell / cells < 2 ? 0 : 1;
                        int theme = Mathf.Abs((key.x * 7 + key.y * 11 + roomX + roomZ * 2) % 3);
                        var prefab = ThemedProp(theme, cell + attempt, rng);
                        if (!prefab) continue;
                        if (level == 3 && usedGravestones.Contains(prefab) && usedGravestones.Count < props.Length)
                            continue;
                        float x = 1.5f + (cell % cells + .25f + (float)rng.NextDouble() * .5f) * 3.4f;
                        float z = 1.5f + (cell / cells + .25f + (float)rng.NextDouble() * .5f) * 3.4f;
                        var prop = Instantiate(prefab, root.transform);
                        if (level == 3)
                        {
                            int prefabIndex = Array.IndexOf(props, prefab);
                            Texture2D texture = propTextures != null && prefabIndex >= 0 && prefabIndex < propTextures.Length
                                ? propTextures[prefabIndex] : null;
                            var material = GraveyardPropMaterial(texture);
                            foreach (var renderer in prop.GetComponentsInChildren<Renderer>())
                                renderer.sharedMaterial = material;
                        }
                        prop.transform.localPosition = new Vector3(x, 0f, z);
                        prop.transform.localRotation = Quaternion.Euler(0f, rng.Next(8) * 45f + (float)(rng.NextDouble() * 12f - 6f), 0f);

                        var renderers = prop.GetComponentsInChildren<Renderer>();
                        if (renderers.Length == 0) { prop.SetActive(false); Destroy(prop); continue; }
                        var bounds = renderers[0].bounds;
                        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                        float height = level == 3 ? 1.5f + (float)rng.NextDouble() * .55f
                            : 1.05f + (float)rng.NextDouble() * .35f;
                        if (bounds.size.y > .001f)
                        {
                            float sourceSize = level == 3
                                ? Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z)
                                : bounds.size.y;
                            prop.transform.localScale *= Mathf.Clamp(height / sourceSize, .01f, 100f);
                        }
                        bounds = renderers[0].bounds;
                        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                        if (level < 3)
                        {
                            float footprint = Mathf.Max(bounds.size.x, bounds.size.z);
                            if (footprint > 2.6f)
                            {
                                prop.transform.localScale *= 2.6f / footprint;
                                bounds = renderers[0].bounds;
                                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                            }
                        }
                        prop.transform.position += Vector3.up * -bounds.min.y;
                        bounds = renderers[0].bounds;
                        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);

                        // Check the artwork footprint, not just the pivot, against walls, doors, and other props.
                        Vector3 localCenter = root.transform.InverseTransformPoint(bounds.center);
                        float radius = Mathf.Max(bounds.extents.x, bounds.extents.z) + .35f;
                        var centerXZ = new Vector2(localCenter.x, localCenter.z);
                        bool blocked = localCenter.x - radius < 1f || localCenter.x + radius > 19f
                            || localCenter.z - radius < 1f || localCenter.z + radius > 19f
                            || IsReservedClearance(key, centerXZ)
                            || IsReservedClearance(key, centerXZ + Vector2.right * radius)
                            || IsReservedClearance(key, centerXZ - Vector2.right * radius)
                            || IsReservedClearance(key, centerXZ + Vector2.up * radius)
                            || IsReservedClearance(key, centerXZ - Vector2.up * radius);
                        if (!blocked)
                            foreach (var doorway in doorClearances)
                                if (Vector2.Distance(centerXZ, doorway) < radius + 2.3f)
                                {
                                    blocked = true;
                                    break;
                                }
                        if (!blocked)
                        {
                            Physics.SyncTransforms();
                            var probeCenter = new Vector3(bounds.center.x, .9f, bounds.center.z);
                            var probeHalf = new Vector3(bounds.extents.x + .28f, .72f, bounds.extents.z + .28f);
                            foreach (var hit in Physics.OverlapBox(probeCenter, probeHalf, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                            {
                                if (hit.transform == prop.transform || hit.transform.IsChildOf(prop.transform) || hit.gameObject == floor) continue;
                                blocked = true;
                                break;
                            }
                        }
                        if (blocked) { prop.SetActive(false); Destroy(prop); continue; }

                        bool movable = level < 3 && (prop.name.ToLowerInvariant().Contains("chair")
                            || prop.name.ToLowerInvariant().Contains("book"));
                        foreach (var oldCollider in prop.GetComponentsInChildren<Collider>()) oldCollider.enabled = false;
                        var col = prop.AddComponent<BoxCollider>();
                        col.center = prop.transform.InverseTransformPoint(bounds.center);
                        var scale = prop.transform.lossyScale;
                        col.size = new Vector3(bounds.size.x / Mathf.Max(.001f, Mathf.Abs(scale.x)),
                            bounds.size.y / Mathf.Max(.001f, Mathf.Abs(scale.y)),
                            bounds.size.z / Mathf.Max(.001f, Mathf.Abs(scale.z)));
                        var existingBody = prop.GetComponent<Rigidbody>();
                        if (existingBody && !movable) existingBody.isKinematic = true;
                        if (movable && !prop.GetComponent<Rigidbody>())
                        {
                            var body = prop.AddComponent<Rigidbody>();
                            body.mass = prop.name.ToLowerInvariant().Contains("chair") ? 8f : 1f;
                            body.linearDamping = 1.2f;
                        }
                        DecorateSurface(root.transform, prop, theme, rng);
                        if (level == 3) usedGravestones.Add(prefab);
                        break;
                    }
                }
            }

            if (enemyPrefab && !(key.x == 0 && key.y == 0))
            {
                var rng = new System.Random((key.x * 83492791) ^ (key.y * 297121507) ^ level ^ seedBias);
                EnemyDifficulty difficulty = GameState.Instance ? GameState.Instance.difficulty : EnemyDifficulty.Normal;
                int spawnAttempts = difficulty == EnemyDifficulty.Easy ? 3 : 4;
                for (int spawnIndex = 0; spawnIndex < spawnAttempts; spawnIndex++)
                {
                    // Easy is the former Hard rate. The higher settings add
                    // more encounters without changing enemy damage or behavior.
                    double chance = difficulty == EnemyDifficulty.Easy
                        ? (spawnIndex == 0 ? 1.0 : spawnIndex == 1 ? .85 : .55)
                        : difficulty == EnemyDifficulty.Normal
                            ? (spawnIndex == 0 ? 1.0 : spawnIndex == 1 ? .9 : spawnIndex == 2 ? .7 : .5)
                            : (spawnIndex == 0 || spawnIndex == 1 ? 1.0 : spawnIndex == 2 ? .9 : .8);
                    if (rng.NextDouble() >= chance) continue;
                    var selected = enemyVariants != null && enemyVariants.Length > 0
                        ? enemyVariants[rng.Next(enemyVariants.Length)]
                        : enemyPrefab;
                    if (!selected) selected = enemyPrefab;

                    // Keep extra chunk-spawned Clowns rare so the 5 signature Weeping Clowns stand out in Level 1.
                    if (level == 1 && selected.name.ToLowerInvariant().Contains("clown") && rng.NextDouble() > .18)
                    {
                        var nonClown = Array.Find(enemyVariants, v => v && !v.name.ToLowerInvariant().Contains("clown"));
                        if (nonClown) selected = nonClown;
                    }

                    // Place reinforcements on clear ground, away from the player and doorways.
                    Physics.SyncTransforms();
                    Vector3 spawnLocal = Vector3.zero;
                    bool foundSpawn = false;
                    for (int attempt = 0; attempt < 16; attempt++)
                    {
                        var candidate = new Vector3(2.5f + (float)rng.NextDouble() * 15f,
                            0f, 2.5f + (float)rng.NextDouble() * 15f);
                        if (IsReservedClearance(key, new Vector2(candidate.x, candidate.z))) continue;
                        Vector3 world = root.transform.TransformPoint(candidate);
                        if ((world - player.position).sqrMagnitude < 9f * 9f) continue;
                        if (Physics.CheckCapsule(world + Vector3.up * .6f,
                            world + Vector3.up * 1.4f, .45f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        spawnLocal = candidate;
                        foundSpawn = true;
                        break;
                    }
                    if (!foundSpawn) continue;

                    var enemy = Instantiate(selected, root.transform);
                    enemy.transform.localPosition = spawnLocal;

                    var renderers = enemy.GetComponentsInChildren<Renderer>();
                    if (renderers.Length > 0)
                    {
                        var bounds = renderers[0].bounds;
                        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                        if (bounds.size.y > .01f) enemy.transform.localScale *= Mathf.Clamp(1.9f / bounds.size.y, .01f, 100f);
                    }

                    string type = selected.name.ToLowerInvariant();
                    if ((level == 1 && type.Contains("clown")) ||
                        (level == 2 && type.Contains("demon")) ||
                        (level == 3 && type.Contains("priest")))
                    {
                        var animator = enemy.GetComponentInChildren<Animator>();
                        if (!animator) animator = enemy.AddComponent<Animator>();
                        if (type.Contains("clown") && clownEnemyController)
                            animator.runtimeAnimatorController = clownEnemyController;
                        else if (type.Contains("priest") && !animator.runtimeAnimatorController && humanoidEnemyController)
                            animator.runtimeAnimatorController = humanoidEnemyController;
                        animator.applyRootMotion = false;

                        var ai = enemy.AddComponent<ClownWeepingStalker>();
                        ai.player = player;
                        ai.view = player.GetComponentInChildren<Camera>();
                        ai.speed = 2.15f;
                        ai.animator = animator;
                    }
                    else
                    {
                        var animator = enemy.GetComponentInChildren<Animator>();
                        if (!animator) animator = enemy.AddComponent<Animator>();
                        if (type.Contains("clown") && clownEnemyController)
                            animator.runtimeAnimatorController = clownEnemyController;
                        else if (type.Contains("dummy") && dummyEnemyController)
                            animator.runtimeAnimatorController = dummyEnemyController;
                        else if (!animator.runtimeAnimatorController && animator.avatar && animator.avatar.isHuman && humanoidEnemyController)
                            animator.runtimeAnimatorController = humanoidEnemyController;
                        animator.applyRootMotion = false;

                        var ai = enemy.AddComponent<EnemyPatrolChase>();
                        ai.player = player;
                        ai.animator = animator;
                        ai.attackDamage = level == 3 ? 14f : type.Contains("butcher") ? 18f : type.Contains("priest") ? 15f : 12f;
                        ai.speed = type.Contains("butcher") ? 1.15f : type.Contains("demon") ? 1.55f : type.Contains("dummy") ? 1.25f : 1.35f;
                        ai.SetLevelPace(level);
                        ai.facePlayerWhileMoving = level == 1 && type.Contains("dummy");
                        ai.health = type.Contains("butcher") ? 75f : type.Contains("demon") ? 60f : 45f;

                        if (type.Contains("demon"))
                        {
                            ai.idleState = "Demon|Idle3";
                            ai.walkState = "Demon|Run1";
                            ai.attackState = "Demon|Punch1";
                        }
                        else if (type.Contains("clown"))
                        {
                            ai.idleState = "True_Clown_Idle";
                            ai.walkState = "True_Clown_Walk";
                            ai.attackState = "True_Clown_Attack1";
                        }
                        else if (type.Contains("dummy"))
                        {
                            ai.idleState = "idle";
                            ai.walkState = "walk";
                            ai.attackState = "attack1";
                        }
                    }
                }
            }

            WorldPickup.PlacePuzzlePickupsInChunk(key, root.transform, floor.GetComponent<Collider>());
            return root;
        }
    }
}
