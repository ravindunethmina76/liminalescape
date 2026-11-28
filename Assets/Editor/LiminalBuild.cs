using System;
using System.Collections.Generic;
using System.Linq;
using LiminalEscape;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class LiminalBuild
{
    const string Root = "Assets/Scenes";

    static GameObject PrepareDoor()
    {
        const string modelPath = "Assets/ImportedDoors/source/Pack 1 Doors 6 Doors.fbx";
        const string texturePath = "Assets/ImportedDoors/textures/doors.png";
        const string materialPath = "Assets/ImportedDoors/WoodenDoorStandard.mat";
        const string prefabPath = "Assets/ImportedDoors/WoodenDoor.prefab";

        AssetDatabase.ImportAsset(modelPath);
        AssetDatabase.ImportAsset(texturePath);
        var model = Asset(modelPath);
        if (!model) return null;

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.shader = Shader.Find("Standard");
        material.color = new Color(.62f, .58f, .52f);
        material.mainTexture = texture;
        EditorUtility.SetDirty(material);

        var source = (GameObject)PrefabUtility.InstantiatePrefab(model);
        var renderer = source.GetComponentsInChildren<Renderer>(true)
            .FirstOrDefault(r => r.name.Contains("Wooden Door"));
        if (!renderer) { UnityEngine.Object.DestroyImmediate(source); return null; }

        var root = new GameObject("WoodenDoor");
        var visual = UnityEngine.Object.Instantiate(renderer.gameObject, root.transform);
        visual.name = "Door artwork";
        foreach (var r in visual.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;

        var bounds = visual.GetComponentInChildren<Renderer>().bounds;
        foreach (var r in visual.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
        float scale = 2.55f / Mathf.Max(.001f, bounds.size.y);
        visual.transform.localScale *= scale;
        bounds = visual.GetComponentInChildren<Renderer>().bounds;
        foreach (var r in visual.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
        visual.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        UnityEngine.Object.DestroyImmediate(source);
        return prefab;
    }

    static void ConvertMaterials()
    {
        var standard = Shader.Find("Standard");
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (!material || material.shader == standard) continue;
            var albedo = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
            if (!albedo && material.HasProperty("_MainTex")) albedo = material.GetTexture("_MainTex");
            var color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") :
                        material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
            var normal = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;
            var metallic = material.HasProperty("_MetallicGlossMap") ? material.GetTexture("_MetallicGlossMap") : null;
            material.shader = standard;
            material.SetColor("_Color", color);
            if (albedo) material.SetTexture("_MainTex", albedo);
            if (normal) { material.SetTexture("_BumpMap", normal); material.EnableKeyword("_NORMALMAP"); }
            if (metallic) { material.SetTexture("_MetallicGlossMap", metallic); material.EnableKeyword("_METALLICGLOSSMAP"); }
            EditorUtility.SetDirty(material);
        }
    }

    static void RemoveMissing(GameObject root)
    {
        foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(transform.gameObject);
    }

    static GameObject Asset(string path) { return AssetDatabase.LoadAssetAtPath<GameObject>(path); }

    static GameObject[] ExistingAssets(params string[] paths)
    {
        var list = new List<GameObject>();
        foreach (var p in paths)
        {
            var a = Asset(p);
            if (a) list.Add(a);
        }
        return list.ToArray();
    }

    static GameObject Model(string filter)
    {
        var guid = AssetDatabase.FindAssets(filter + " t:Model", new[] { "Assets" }).FirstOrDefault();
        return guid == null ? null : Asset(AssetDatabase.GUIDToAssetPath(guid));
    }

    static GameObject Prop(GameObject prefab, string name, Vector3 pos, float maxHeight = 2f, bool addFallbackCollider = true)
    {
        var go = prefab ? (GameObject)PrefabUtility.InstantiatePrefab(prefab) : GameObject.CreatePrimitive(PrimitiveType.Capsule);
        RemoveMissing(go);
        go.name = name;
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            var bounds = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
            if (bounds.size.y > .001f) go.transform.localScale *= Mathf.Clamp(maxHeight / bounds.size.y, .01f, 100f);
            renderers = go.GetComponentsInChildren<Renderer>();
            bounds = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
            go.transform.position = pos + Vector3.up * (-bounds.min.y);
        }
        else go.transform.position = pos;

        if (addFallbackCollider && !go.GetComponentInChildren<Collider>()) go.AddComponent<BoxCollider>();
        return go;
    }

    static GameObject Cube(string name, Vector3 pos, Vector3 scale, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = pos;
        go.transform.localScale = scale;
        var mat = new Material(Shader.Find("Standard"));
        mat.color = color;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static void Pickup(PickupKind kind, string title, string id, Vector3 pos, GameObject art)
    {
        var go = Prop(art, title, pos, .55f);
        var p = go.AddComponent<WorldPickup>();
        p.kind = kind;
        p.displayName = title;
        p.itemId = id;
        if (kind == PickupKind.Key)
        {
            p.keyId = id;
            if (!string.IsNullOrEmpty(id))
            {
                var symbol = new GameObject("Matching key symbol");
                symbol.transform.SetParent(go.transform, false);
                symbol.transform.localPosition = new Vector3(0f, .75f, 0f);
                var text = symbol.AddComponent<TextMesh>();
                text.text = title.Substring(0, 1);
                text.anchor = TextAnchor.MiddleCenter;
                text.characterSize = .08f;
                text.fontSize = 32;
                text.color = new Color(.4f, .33f, .19f);
                symbol.AddComponent<NearbySymbol>().revealDistance = 2.2f;
            }
        }
    }

    static void Attacker(string path, string name, Vector3 position, Transform player)
    {
        var enemy = Prop(Asset(path), name, position, 1.9f, false);
        var ai = enemy.AddComponent<EnemyPatrolChase>();
        ai.player = player;
        ai.health = path.Contains("Butcher") ? 75f : 55f;
        ai.speed = path.Contains("Butcher") ? 1.15f : 1.35f;
        ai.attackDamage = path.Contains("Butcher") ? 18f : 14f;
        ai.animator = enemy.GetComponentInChildren<Animator>();
        if ((!ai.animator || !ai.animator.runtimeAnimatorController) && path.Contains("Zombie"))
            ai.animator = SetupAnimator(enemy, "Assets/Zombie/Animations/Zombie.controller");
    }

    static void MakeLevel(int level)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        // Level 1: Night School, Level 2: Haunted Hotel, Level 3: Realistic Graveyard
        string sceneName = level == 1 ? "Scene_Level1_Kindergarten" : level == 2 ? "Scene_Level2_Backrooms" : "Scene_Level3_Graveyard";

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = level == 3
            ? new Color(.004f, .006f, .010f)
            : level == 2
                ? new Color(.014f, .011f, .008f)
                : new Color(.010f, .012f, .018f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = level == 3 ? .075f : level == 2 ? .055f : .052f;
        RenderSettings.fogColor = level == 3
            ? new Color(.012f, .016f, .024f)
            : level == 2
                ? new Color(.035f, .028f, .018f)
                : new Color(.020f, .025f, .036f);

        var state = new GameObject("Persistent Game State");
        state.AddComponent<GameState>();

        var player = new GameObject("Player");
        player.transform.position = new Vector3(10, 0, 10);
        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = .35f;
        cc.center = new Vector3(0, .9f, 0);
        cc.skinWidth = .025f;
        cc.stepOffset = .2f;

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(player.transform);
        camGo.transform.localPosition = new Vector3(0, 1.65f, 0);
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 62;
        cam.nearClipPlane = .05f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = RenderSettings.fogColor * .35f;
        camGo.AddComponent<AudioListener>();

        var torchGo = new GameObject("Torch");
        torchGo.transform.SetParent(camGo.transform);
        torchGo.transform.localPosition = new Vector3(.22f, -.18f, .3f);
        var torch = torchGo.AddComponent<Light>();
        torch.type = LightType.Spot;
        torch.range = 24f;
        torch.spotAngle = 46f;
        torch.intensity = 5.5f;
        torch.color = new Color(.95f, .96f, .88f);
        torch.shadows = LightShadows.Soft;
        torch.enabled = true;

        var controller = player.AddComponent<FirstPersonController>();
        controller.view = cam;
        controller.torch = torch;
        var interaction = player.AddComponent<PlayerInteraction>();
        interaction.view = cam;
        var weapon = player.AddComponent<WeaponController>();
        weapon.view = cam;
        weapon.handgunView = WeaponView(Asset("Assets/Low Poly Weapons VOL.1/Prefabs/M1911.prefab"), camGo.transform, "Handgun View", new Vector3(.34f, -.29f, .65f), .32f);
        weapon.shotgunView = WeaponView(Asset("Assets/Low Poly Weapons VOL.1/Prefabs/Bennelli_M4.prefab"), camGo.transform, "Shotgun View", new Vector3(.38f, -.34f, .85f), .75f);
        weapon.shotgunView.SetActive(false);

        var hud = new GameObject("HUD").AddComponent<HUDController>();
        hud.player = controller;
        hud.interaction = interaction;
        hud.weapon = weapon;

        var sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = level == 3 ? .004f : .004f;
        sun.color = level == 3 ? new Color(.45f, .55f, .8f) : new Color(.65f, .7f, .85f);
        sun.transform.rotation = Quaternion.Euler(45, -30, 0);

        var streamer = new GameObject("20m Chunk Streamer").AddComponent<InfiniteChunkStreamer>();
        streamer.level = level;
        streamer.player = player.transform;
        streamer.bandagePrefab = Asset("Assets/HorrorHealingPack/FirstAid/Prefab/FirstAid_Red.prefab");
        streamer.pillsPrefab = Asset("Assets/HorrorHealingPack/Pills/Prefabs/Pill_RoundedBundleWhite.prefab");
        if (level < 3) streamer.doorPrefab = Asset("Assets/ImportedDoors/WoodenDoor.prefab");
        // Chunk-streamer enemy pools follow each level's roster.
        streamer.enemyPrefab = level == 1
            ? Model("dummy")
            : level == 2
                ? Asset("Assets/Demon Horror Creature with Weapon/Prefabs/Demon_default.prefab")
                : Asset("Assets/Cursed Priest/Prefab/Priest.prefab");
        streamer.humanoidEnemyController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Zombie/Animations/Zombie.controller");
        streamer.clownEnemyController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/True_Horror/True_Clown/Animations/Demonstration.controller");
        streamer.dummyEnemyController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/True_Horror/True_Dummy/Demonstration.controller");
        streamer.enemyVariants = level == 1
            // Level 1: ONLY mannequin dummies and weeping clowns — no zombies/demons here
            ? new[] { Model("dummy"), Model("dummy"), Model("true_clown") }
            : level == 2
                // Level 2: weeping demon, female zombie, male zombie, and butcher.
                ? new[] { Asset("Assets/Demon Horror Creature with Weapon/Prefabs/Demon_default.prefab"),
                          Asset("Assets/Female Zombie/Prefabs/Female Zombie.prefab"),
                          Asset("Assets/Zombie/Prefabs/Zombie1.prefab"),
                          Asset("Assets/Butcher/Prefabs/Butcher_Dirty.prefab") }
                : new[] { Asset("Assets/Cursed Priest/Prefab/Priest.prefab"),
                          Asset("Assets/Demon Horror Creature with Weapon/Prefabs/Demon_default.prefab"),
                          Asset("Assets/Female Zombie/Prefabs/Female Zombie.prefab"),
                          Asset("Assets/Zombie/Prefabs/Zombie1.prefab"),
                          Asset("Assets/Zombie/Prefabs/Zombie2.prefab"),
                          Asset("Assets/Zombie/Prefabs/Zombie3.prefab"),
                          Asset("Assets/Butcher/Prefabs/Butcher_Dirty.prefab") };

        if (level == 1)
        {
            // Night School / Classroom theme
            streamer.floorTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Kindergarten - interior and props/Models/Textures/floor_AlbedoTransparency.png");
            streamer.wallTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Kindergarten - interior and props/Models/Textures/wall_diffuse.png");
            streamer.props = ExistingAssets(
                "Assets/school/Prefabs/props/board.prefab",
                "Assets/school/Prefabs/props/board1.prefab",
                "Assets/school/Prefabs/props/table1.prefab",
                "Assets/school/Prefabs/props/table2.prefab",
                "Assets/school/Prefabs/props/chair.prefab",
                "Assets/school/Prefabs/props/chair1.prefab",
                "Assets/school/Prefabs/props/locker.prefab",
                "Assets/school/Prefabs/props/locker1.prefab",
                "Assets/school/Prefabs/props/rack.prefab",
                "Assets/school/Prefabs/props/rack1.prefab",
                "Assets/school/Prefabs/props/book.prefab",
                "Assets/school/Prefabs/props/computer.prefab",
                "Assets/school/Prefabs/props/projector.prefab",
                "Assets/Kindergarten - interior and props/Models/Prefabs/table.prefab",
                "Assets/Kindergarten - interior and props/Models/Prefabs/high_chair.prefab",
                "Assets/Kindergarten - interior and props/Models/Prefabs/cupboard.prefab"
            );
        }
        if (level == 2)
        {
            // Haunted Hotel theme
            var carpet = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/True_Horror/True_Dummy/Example_Map/Materials/carpet_diffuse.png");
            var hotelWall = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/True_Horror/True_Dummy/Example_Map/Materials/wall_diffuse.png");
            streamer.floorTexture = carpet ? carpet : AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LoafbrrAssets/BackroomsLikeAssetRe/Textures/BRF_A/BRF_A_Diffuse_1K.png");
            streamer.wallTexture = hotelWall ? hotelWall : AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LoafbrrAssets/BackroomsLikeAssetRe/Textures/BRW_A/BRW_A_Diffuse_1K.png");
            streamer.ceilingTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LoafbrrAssets/BackroomsLikeAssetRe/Textures/BRC_A/BRC_A_Diffuse_1K.png");
            streamer.props = ExistingAssets(
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)SingleBed.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)BedsideTable.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)BedsideLight.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)Wardrobe.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)Dresser.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)Sofa.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)CoffeTable.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)Chair1.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)Mirror1.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)CoatHanger.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)Minifridge.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)Rack.prefab",
                "Assets/nappin/HouseInteriorPack/Prefabs/(Prb)Desk.prefab"
            );
        }
        if (level == 3)
        {
            // Realistic & Creepy Graveyard theme with full asset roster
            streamer.props = ExistingAssets(
                "Assets/Graveyard/FBX/gravestone_1/gravestone_1.fbx",
                "Assets/Graveyard/FBX/gravestone_1/gravestone1_1.fbx",
                "Assets/Graveyard/FBX/gravestone_1/gravestone2_1.fbx",
                "Assets/Graveyard/FBX/gravestone_3/gravestone_3.fbx",
                "Assets/Graveyard/FBX/gravestone_3/gravestone1_3.fbx",
                "Assets/Graveyard/FBX/gravestone_3/gravestone2_3.fbx",
                "Assets/Graveyard/FBX/gravestone_3/gravestone4_3.fbx",
                "Assets/Graveyard/FBX/gravestone_4/gravestone_4.fbx",
                "Assets/Graveyard/FBX/gravestone_4/gravestone1_4.fbx",
                "Assets/Graveyard/FBX/gravestone_4/gravestone2_4.fbx",
                "Assets/Graveyard/FBX/gravestone_5/gravestone_5.fbx",
                "Assets/Graveyard/FBX/gravestone_5/gravestone1_5.fbx",
                "Assets/Graveyard/FBX/gravestone_5/gravestone2_5.fbx",
                "Assets/Graveyard/FBX/gravestone_2/gravestone1_2.fbx",
                "Assets/Graveyard/FBX/gravestone_2/gravestone2_2.fbx",
                "Assets/Graveyard/FBX/gravestone_3/gravestone1_3.fbx",
                "Assets/Graveyard/FBX/croix/croix_1.fbx",
                "Assets/Graveyard/FBX/croix/croix2_1.fbx",
                "Assets/Graveyard/FBX/croix/croix3_1.fbx"
            );
        }

        var altar = Cube("Portal Altar", new Vector3(10, .5f, 17), new Vector3(2, 1, 1), level == 3 ? Color.gray : new Color(.15f, .65f, .7f)).AddComponent<PortalAltar>();
        altar.level = level;
        altar.requiredCount = 5;
        hud.altar = altar;
        var portal = Cube("Portal", new Vector3(10, 2.5f, 18), new Vector3(2.5f, 3.5f, .2f), Color.cyan);
        altar.portal = portal.GetComponent<Renderer>();
        altar.portal.enabled = false;

        string[] l1Names = { "Chalkboard Key", "Broken Bell", "Class Photo", "Principal's Seal", "Music Box" };
        string[] l2Names = { "Master Keycard", "Room 217 Tag", "Lobby Bell", "Bloody Ledger", "Suite Key" };
        string[] l3Names = { "Iron Chalice", "Crypt Key", "Cursed Rosary", "Bone Relic", "Soul Lantern" };
        for (int i = 0; i < 5; i++)
        {
            string title = level == 1 ? l1Names[i] : level == 2 ? l2Names[i] : l3Names[i];
            Pickup(PickupKind.Puzzle, title, level + ":" + i, new Vector3(5 + i * 4, .1f, 15),
                level == 3 ? Asset("Assets/Graveyard/FBX/croix/croix_1.fbx") : null);
        }

        Pickup(PickupKind.Bandage, "Bandage", "", new Vector3(7, .1f, 7), Asset("Assets/HorrorHealingPack/FirstAid/Prefab/FirstAid_Red.prefab"));
        Pickup(PickupKind.Pills, "Pills", "", new Vector3(13, .1f, 7), Asset("Assets/HorrorHealingPack/Pills/Prefabs/Pill_RoundedBundleWhite.prefab"));
        if (level < 3)
        {
            Pickup(PickupKind.Key, "◆ Sun Room Key", level + ":sun", new Vector3(8f, .1f, 7f), null);
            Pickup(PickupKind.Key, "▲ Moon Room Key", level + ":moon", new Vector3(12f, .1f, 7f), null);
        }
        var supplyPositions = new[] { new Vector3(29, .1f, 14), new Vector3(45, .1f, 32), new Vector3(-28, .1f, 31), new Vector3(-46, .1f, 69), new Vector3(69, .1f, 56), new Vector3(8, .1f, 65) };
        for (int i = 0; i < supplyPositions.Length; i++)
            Pickup(i % 2 == 0 ? PickupKind.Bandage : PickupKind.Pills,
                i % 2 == 0 ? "Bandage" : "Pills", "", supplyPositions[i],
                i % 2 == 0 ? Asset("Assets/HorrorHealingPack/FirstAid/Prefab/FirstAid_Red.prefab")
                           : Asset("Assets/HorrorHealingPack/Pills/Prefabs/Pill_RoundedBundleWhite.prefab"));

        if (level == 2) Pickup(PickupKind.Shotgun, "Shotgun", "", new Vector3(12, .1f, 13), Asset("Assets/Low Poly Weapons VOL.1/Prefabs/Bennelli_M4.prefab"));

        if (level == 1)
        {
            // ── Level 1: Night School ────────────────────────────────────────────
            // Attacking Mannequins (dummy FBX) patrolling the hallways
            var dummy = Model("dummy");
            Vector3[] mannequinSpawns =
            {
                new Vector3( 4f, 0f, 23f),
                new Vector3( 9f, 0f, 23f),
                new Vector3(14f, 0f, 23f),
                new Vector3(-5f, 0f, 30f),
                new Vector3(20f, 0f, 35f),
            };
            foreach (var sp in mannequinSpawns)
            {
                var mannequin = Prop(dummy, "Attacking Mannequin", sp, 1.8f, false);
                var ai = mannequin.AddComponent<EnemyPatrolChase>();
                ai.player = player.transform;
                ai.speed = 1.25f;
                ai.health = 45f;
                ai.attackDamage = 10f;
                ai.idleState = "idle";
                ai.walkState = "walk";
                ai.attackState = "attack1";
                ai.animator = SetupAnimator(mannequin, "Assets/True_Horror/True_Dummy/Demonstration.controller");
            }

            // 5 RE8-style Weeping Clowns — freeze when you look, die after 60s stare
            Vector3[] clownSpawns =
            {
                new Vector3(10f, 0f, 22f),
                new Vector3(-10f, 0f, 12f),
                new Vector3(28f, 0f, 10f),
                new Vector3(10f, 0f, -10f),
                new Vector3(28f, 0f, 28f)
            };
            for (int i = 0; i < clownSpawns.Length; i++)
            {
                var clownObject = Prop(Model("true_clown"), "Weeping Clown " + (i + 1), clownSpawns[i], 1.9f, false);
                var clown = clownObject.AddComponent<ClownWeepingStalker>();
                clown.player = player.transform;
                clown.view = cam;
                clown.speed = 2.15f;
                clown.health = 420f;
                clown.stareKillTime = 60f;
                clown.animator = SetupAnimator(clownObject, "Assets/True_Horror/True_Clown/Animations/Demonstration.controller");
            }
        }
        else if (level == 2)
        {
            Vector3[] demonSpawns = { new Vector3(10f, 0f, 15f), new Vector3(25f, 0f, 20f), new Vector3(-8f, 0f, 30f) };
            for (int i = 0; i < demonSpawns.Length; i++)
            {
                var demonObject = Prop(Asset("Assets/Demon Horror Creature with Weapon/Prefabs/Demon_default.prefab"),
                    "Weeping Demon " + (i + 1), demonSpawns[i], 1.9f, false);
                var demon = demonObject.AddComponent<ClownWeepingStalker>();
                demon.player = player.transform;
                demon.view = cam;
                demon.speed = 2.15f;
                demon.health = 420f;
                demon.stareKillTime = 60f;
                demon.animator = demonObject.GetComponentInChildren<Animator>();
            }
            Attacker("Assets/Female Zombie/Prefabs/Female Zombie.prefab", "Undead Hotel Guest", new Vector3(18f, 0f, 10f), player.transform);
            Attacker("Assets/Zombie/Prefabs/Zombie1.prefab", "Male Zombie", new Vector3(-15f, 0f, 18f), player.transform);
            Attacker("Assets/Butcher/Prefabs/Butcher_Dirty.prefab", "Hotel Butcher", new Vector3(32f, 0f, 28f), player.transform);
        }
        else
        {
            Vector3[] priestSpawns = { new Vector3(10f, 0f, 15f), new Vector3(25f, 0f, 20f),
                new Vector3(-15f, 0f, 18f), new Vector3(32f, 0f, 28f) };
            for (int i = 0; i < priestSpawns.Length; i++)
            {
                var priestObject = Prop(Asset("Assets/Cursed Priest/Prefab/Priest.prefab"),
                    "Weeping Priest " + (i + 1), priestSpawns[i], 1.9f, false);
                var priest = priestObject.AddComponent<ClownWeepingStalker>();
                priest.player = player.transform;
                priest.view = cam;
                priest.speed = 2.15f;
                priest.health = 420f;
                priest.stareKillTime = 60f;
                priest.animator = priestObject.GetComponentInChildren<Animator>();
            }
            Attacker("Assets/Zombie/Prefabs/Zombie1.prefab", "Grave Zombie", new Vector3(-8f, 0f, 30f), player.transform);
            Attacker("Assets/Zombie/Prefabs/Zombie2.prefab", "Rotting Walker", new Vector3(18f, 0f, 10f), player.transform);
            Attacker("Assets/Zombie/Prefabs/Zombie3.prefab", "Crawling Dead", new Vector3(40f, 0f, 35f), player.transform);
            Attacker("Assets/Female Zombie/Prefabs/Female Zombie.prefab", "Graveyard Wraith", new Vector3(-22f, 0f, 12f), player.transform);
            Attacker("Assets/Butcher/Prefabs/Butcher_Dirty.prefab", "Graveyard Butcher", new Vector3(30f, 0f, 34f), player.transform);
            Attacker("Assets/Demon Horror Creature with Weapon/Prefabs/Demon_default.prefab", "Graveyard Demon", new Vector3(-30f, 0f, 32f), player.transform);
        }

        EditorSceneManager.SaveScene(scene, Root + "/" + sceneName + ".unity");
    }

    [MenuItem("Liminal Escape/Build Playable Scenes")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "Scenes");
        ConvertMaterials();
        PrepareDoor();
        for (int i = 1; i <= 3; i++) MakeLevel(i);
        var victory = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Persistent Game State").AddComponent<GameState>();
        new GameObject("Victory HUD").AddComponent<HUDController>();
        var victoryCamera = new GameObject("Main Camera");
        victoryCamera.tag = "MainCamera";
        victoryCamera.AddComponent<Camera>();
        victoryCamera.AddComponent<AudioListener>();
        EditorSceneManager.SaveScene(victory, Root + "/Scene_Victory.unity");
        EditorBuildSettings.scenes = new[] { "Scene_Level1_Kindergarten", "Scene_Level2_Backrooms", "Scene_Level3_Graveyard", "Scene_Victory" }
            .Select(n => new EditorBuildSettingsScene(Root + "/" + n + ".unity", true)).ToArray();
        EditorSceneManager.OpenScene(Root + "/Scene_Level1_Kindergarten.unity");
        AssetDatabase.SaveAssets();
        Debug.Log("Liminal Escape scenes generated and added to Build Settings.");
    }

    static GameObject WeaponView(GameObject prefab, Transform camera, string name, Vector3 localPosition, float length)
    {
        var go = prefab ? (GameObject)PrefabUtility.InstantiatePrefab(prefab) : GameObject.CreatePrimitive(PrimitiveType.Cube);
        RemoveMissing(go);
        go.name = name;
        go.transform.SetParent(camera, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(0, -90, 0);
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            if (bounds.size.magnitude > .001f) go.transform.localScale *= length / bounds.size.magnitude;
        }
        foreach (var col in go.GetComponentsInChildren<Collider>()) col.enabled = false;
        return go;
    }

    static Animator SetupAnimator(GameObject root, string controllerPath)
    {
        var animator = root.GetComponentInChildren<Animator>();
        if (!animator) animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
        animator.applyRootMotion = false;
        return animator;
    }
}
