using System;
using System.Collections.Generic;
using System.IO;
using FpsGame.Weapons;
using MobileTacticalFPS.Audio;
using MobileTacticalFPS.Gameplay;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Player;
using MobileTacticalFPS.UI;
using MobileTacticalFPS.VFX;
using MobileTacticalFPS.Weapons;
using TMPro;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using UnityEngine.UI;

namespace MobileTacticalFPS.Editor
{
    public static class Phase3SetupBuilder
    {
        private const string PlayerPrefabPath = "Assets/_Game/Prefabs/Player.prefab";
        private const string AudioPrefabPath = "Assets/_Game/Prefabs/AudioManager.prefab";

        private const string AkDataPath = "Assets/_Game/Data/WeaponData_AK74.asset";
        private const string PistolDataPath = "Assets/_Game/Data/WeaponData_M1911.asset";
        private const string RpgDataPath = "Assets/_Game/Data/WeaponData_RPG7.asset";

        private const string AkPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/AK74.prefab";
        private const string PistolPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/M1911.prefab";
        private const string RpgPrefabPath = "Assets/ThirdParty/Weapons/Prefabs/RPG7.prefab";
        private const string M2PrefabPath = "Assets/ThirdParty/Weapons/Prefabs/M2_50cal.prefab";
        private const string ProtectionPrefabPath = "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Protection_001.prefab";
        private const string HeliPrefabPath = "Assets/ThirdParty/Military_Free/Prefabs/Vehicles/Helicopter_001.prefab";

        private const string DronePrefabPath = "Assets/_Game/Prefabs/Air/Drone_LowPoly.prefab";
        private const string JetPrefabPath = "Assets/_Game/Prefabs/Air/FighterJet_LowPoly.prefab";
        private const string BixiTurretPrefabPath = "Assets/_Game/Prefabs/Weapons/BixiTurret.prefab";

        private const string HmgWavPath = "Assets/_Game/Audio/SFX/sfx_hmg_shot.wav";
        private const string JetContrailVfxPath = "Assets/_Game/VFX/VFX_JetContrail.prefab";

        private const string L1ConfigPath = "Assets/_Game/Data/LevelConfig_01_MineAmbush.asset";
        private const string L2ConfigPath = "Assets/_Game/Data/LevelConfig_02_RpgConvoy.asset";
        private const string L3ConfigPath = "Assets/_Game/Data/LevelConfig_03_DroneDefense.asset";
        private const string L4ConfigPath = "Assets/_Game/Data/LevelConfig_04_HelicopterDown.asset";
        private const string L5ConfigPath = "Assets/_Game/Data/LevelConfig_05_BixiAntiAir.asset";

        private const string L1ScenePath = "Assets/_Game/Scenes/Level01_MineAmbush.unity";
        private const string L2ScenePath = "Assets/_Game/Scenes/Level02_RpgConvoy.unity";
        private const string L3ScenePath = "Assets/_Game/Scenes/Level03_DroneDefense.unity";
        private const string L4ScenePath = "Assets/_Game/Scenes/Level04_HelicopterDown.unity";
        private const string L5ScenePath = "Assets/_Game/Scenes/Level05_BixiAntiAir.unity";
        private const string SandboxScenePath = "Assets/_Game/Scenes/Phase1_Sandbox.unity";

        [MenuItem("MobileTacticalFPS/Build Phase 3 Levels")]
        public static void BuildAllPhase3()
        {
            EnsureFolders();

            GenerateHmgAudioClip();
            UpdateAudioManagerPrefab();
            CreateJetContrailVfx();

            CreateDronePrefab();
            CreateFighterJetPrefab();
            CreateBixiTurretPrefab();

            CreateAndChainLevelConfigs();

            BuildLevel03();
            BuildLevel04();
            BuildLevel05();

            UpdateBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            VerifyAllBuildScenes();
            Debug.Log("[Phase3SetupBuilder] Phase 3 build completed cleanly.");
        }

        public static void BuildAndVerifyFromCommandLine()
        {
            BuildAllPhase3();
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                "Assets/_Game/Models",
                "Assets/_Game/Materials",
                "Assets/_Game/Prefabs/Air",
                "Assets/_Game/Prefabs/Weapons",
                "Assets/_Game/Audio/SFX",
                "Assets/_Game/VFX",
                "Assets/_Game/Data",
                "Assets/_Game/Scenes"
            };

            foreach (string d in dirs)
            {
                if (!AssetDatabase.IsValidFolder(d))
                {
                    string parent = Path.GetDirectoryName(d).Replace('\\', '/');
                    string leaf = Path.GetFileName(d);
                    AssetDatabase.CreateFolder(parent, leaf);
                }
            }
        }

        private static void GenerateHmgAudioClip()
        {
            int sampleRate = 44100;
            float duration = 0.22f;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(5050);

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float punch = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(175f, 52f, Mathf.Min(1f, t * 14f)) * t) * Mathf.Exp(-t * 24f);
                float midSnap = Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 48f) * 0.45f;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 20f) * 0.72f;
                data[i] = Mathf.Clamp((punch * 0.9f + midSnap + noise) * 0.85f, -0.98f, 0.98f);
            }

            WriteMonoWav(HmgWavPath, data, sampleRate);
            AssetDatabase.ImportAsset(HmgWavPath, ImportAssetOptions.ForceUpdate);
        }

        private static void UpdateAudioManagerPrefab()
        {
            AudioClip hmgClip = AssetDatabase.LoadAssetAtPath<AudioClip>(HmgWavPath);
            GameObject root = PrefabUtility.LoadPrefabContents(AudioPrefabPath);
            if (!root)
                return;

            AudioManager am = root.GetComponent<AudioManager>();
            if (am)
                WireField(am, "hmgShotClip", hmgClip);

            PrefabUtility.SaveAsPrefabAsset(root, AudioPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void CreateJetContrailVfx()
        {
            Material particleMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/VFX/Mat_MobileParticle.mat");
            GameObject go = new GameObject("VFX_JetContrail");
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.duration = 2f;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            main.startColor = new Color(0.92f, 0.94f, 0.98f, 0.48f);
            main.maxParticles = 48;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 24f;

            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
            sz.enabled = true;
            AnimationCurve curve = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.8f));
            sz.size = new ParticleSystem.MinMaxCurve(1f, curve);

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            if (particleMat)
                r.sharedMaterial = particleMat;

            PrefabUtility.SaveAsPrefabAsset(go, JetContrailVfxPath);
            UnityEngine.Object.DestroyImmediate(go);
        }

        private static void CreateDronePrefab()
        {
            GameObject droneFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/QuadcopterDrone.fbx");
            GameObject root = new GameObject("Drone_LowPoly");

            Transform[] rotorTransforms = new Transform[4];
            if (droneFbx)
            {
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(droneFbx, root.transform);
                model.name = "QuadcopterDroneModel";
                // FBX nose (-Z) rotated 180° Y so nose (+Z) aligns with flight forward tangent
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                model.transform.localScale = Vector3.one * 1.25f;

                foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);

                rotorTransforms[0] = FindChildRecursive(model.transform, "Rotor_FL");
                rotorTransforms[1] = FindChildRecursive(model.transform, "Rotor_FR");
                rotorTransforms[2] = FindChildRecursive(model.transform, "Rotor_BL");
                rotorTransforms[3] = FindChildRecursive(model.transform, "Rotor_BR");
            }
            else
            {
                Material hullMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Drone_Hull.mat", new Color(0.16f, 0.18f, 0.21f, 1f), 0.35f);
                Material accentMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Drone_Beacon.mat", new Color(0.98f, 0.28f, 0.08f, 1f), 0.2f);
                Material rotorMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Drone_Rotor.mat", new Color(0.72f, 0.74f, 0.78f, 1f), 0.45f);

                Mesh hullMesh = BuildLowPolyDroneHullMesh();
                AssetDatabase.CreateAsset(hullMesh, "Assets/_Game/Models/Mesh_Drone_Hull.asset");
                Mesh rotorMesh = BuildFlatBladeMesh(0.72f, 0.09f);
                AssetDatabase.CreateAsset(rotorMesh, "Assets/_Game/Models/Mesh_Drone_Rotor.asset");

                GameObject visual = new GameObject("HullVisual");
                visual.transform.SetParent(root.transform, false);
                visual.AddComponent<MeshFilter>().sharedMesh = hullMesh;
                visual.AddComponent<MeshRenderer>().sharedMaterial = hullMat;

                GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(beacon.GetComponent<Collider>());
                beacon.name = "SensorBeacon";
                beacon.transform.SetParent(root.transform, false);
                beacon.transform.localPosition = new Vector3(0f, -0.18f, 0.22f);
                beacon.transform.localScale = new Vector3(0.32f, 0.24f, 0.36f);
                beacon.GetComponent<MeshRenderer>().sharedMaterial = accentMat;

                string[] rotorNames = { "Rotor_FL", "Rotor_FR", "Rotor_BL", "Rotor_BR" };
                Vector3[] armDirs =
                {
                    new Vector3(-1f, 0f, 1f).normalized,
                    new Vector3(1f, 0f, 1f).normalized,
                    new Vector3(-1f, 0f, -1f).normalized,
                    new Vector3(1f, 0f, -1f).normalized
                };
                for (int i = 0; i < 4; i++)
                {
                    GameObject rotorGo = new GameObject(rotorNames[i]);
                    rotorGo.transform.SetParent(root.transform, false);
                    rotorGo.transform.localPosition = armDirs[i] * 0.92f + Vector3.up * 0.18f;
                    rotorGo.AddComponent<MeshFilter>().sharedMesh = rotorMesh;
                    rotorGo.AddComponent<MeshRenderer>().sharedMaterial = rotorMat;
                    rotorTransforms[i] = rotorGo.transform;
                }
            }

            SphereCollider sc = root.AddComponent<SphereCollider>();
            sc.radius = 1.45f;

            AirTarget air = root.AddComponent<AirTarget>();
            WireField(air, "targetDisplayName", "Keşif Dronu");
            WireField(air, "movementMode", (int)AirMovementMode.HoverPatrol);
            WireField(air, "endOfPathBehavior", (int)AirEndBehavior.Loop);
            WireField(air, "speed", 8.5f);
            WireField(air, "maxHealth", 60f);
            WireField(air, "bulletMultiplier", 1f);
            WireField(air, "rocketMultiplier", 3f);
            WireField(air, "explosionMultiplier", 2f);
            WireField(air, "hoverBobAmplitude", 0.7f);
            WireField(air, "hoverBobFrequency", 1.8f);
            WireField(air, "hoverPingPong", true);
            WireField(air, "wreckSmokeVfxPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_WreckSmoke.prefab"));
            WireField(air, "crashExplosionVfxPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab"));

            AirTarget.RotorSpinEntry[] rotorEntries = new AirTarget.RotorSpinEntry[4];
            for (int i = 0; i < 4; i++)
            {
                rotorEntries[i] = new AirTarget.RotorSpinEntry
                {
                    rotor = rotorTransforms[i],
                    localAxis = Vector3.up,
                    degreesPerSecond = (i % 2 == 0) ? 1600f : -1600f
                };
            }
            WireRotors(air, rotorEntries);

            int tris = CountMeshTriangles(root);
            Debug.Log($"[Phase3SetupBuilder] Created Drone_LowPoly.prefab (source={(droneFbx ? "QuadcopterDrone.fbx" : "Procedural")}, {tris} tris).");

            PrefabUtility.SaveAsPrefabAsset(root, DronePrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void CreateFighterJetPrefab()
        {
            Material fuselageMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/FighterJet_Body.mat", new Color(0.28f, 0.31f, 0.36f, 1f), 0.35f);
            Material trimMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/FighterJet_Trim.mat", new Color(0.92f, 0.34f, 0.12f, 1f), 0.25f);
            Material canopyMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/FighterJet_Canopy.mat", new Color(0.10f, 0.22f, 0.34f, 1f), 0.85f);

            Mesh jetMesh = BuildLowPolyFighterJetMesh();
            AssetDatabase.CreateAsset(jetMesh, "Assets/_Game/Models/Mesh_FighterJet.asset");

            Mesh wingMesh = BuildSweptWingPairMesh();
            AssetDatabase.CreateAsset(wingMesh, "Assets/_Game/Models/Mesh_FighterJet_Wings.asset");

            GameObject root = new GameObject("FighterJet_LowPoly");

            GameObject bodyGo = new GameObject("Fuselage");
            bodyGo.transform.SetParent(root.transform, false);
            bodyGo.AddComponent<MeshFilter>().sharedMesh = jetMesh;
            bodyGo.AddComponent<MeshRenderer>().sharedMaterial = fuselageMat;

            GameObject wingsGo = new GameObject("SweptWings");
            wingsGo.transform.SetParent(root.transform, false);
            wingsGo.AddComponent<MeshFilter>().sharedMesh = wingMesh;
            wingsGo.AddComponent<MeshRenderer>().sharedMaterial = trimMat;

            // Cockpit canopy capsule
            GameObject canopy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            UnityEngine.Object.DestroyImmediate(canopy.GetComponent<Collider>());
            canopy.name = "Canopy";
            canopy.transform.SetParent(root.transform, false);
            canopy.transform.localPosition = new Vector3(0f, 0.62f, 2.2f);
            canopy.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            canopy.transform.localScale = new Vector3(0.82f, 1.65f, 0.68f);
            canopy.GetComponent<MeshRenderer>().sharedMaterial = canopyMat;

            // Twin vertical tail stabilizers
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject fin = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(fin.GetComponent<Collider>());
                fin.name = side < 0 ? "TailFin_L" : "TailFin_R";
                fin.transform.SetParent(root.transform, false);
                fin.transform.localPosition = new Vector3(side * 1.15f, 1.15f, -4.1f);
                fin.transform.localRotation = Quaternion.Euler(-22f, 0f, side * -16f);
                fin.transform.localScale = new Vector3(0.14f, 1.85f, 1.7f);
                fin.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
            }

            // Contrail VFX at tail
            GameObject contrailPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(JetContrailVfxPath);
            if (contrailPrefab)
            {
                GameObject trail = (GameObject)PrefabUtility.InstantiatePrefab(contrailPrefab, root.transform);
                trail.transform.localPosition = new Vector3(0f, 0.1f, -5.8f);
                trail.transform.localRotation = Quaternion.identity;
            }

            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.25f, 0f);
            bc.size = new Vector3(11.5f, 2.8f, 12.5f);

            SphereCollider assist = root.AddComponent<SphereCollider>();
            assist.center = Vector3.zero;
            assist.radius = 5.4f;

            AirTarget air = root.AddComponent<AirTarget>();
            WireField(air, "targetDisplayName", "Savaş Uçağı");
            WireField(air, "movementMode", (int)AirMovementMode.SplineFlight);
            WireField(air, "endOfPathBehavior", (int)AirEndBehavior.EscapeAndFail);
            WireField(air, "speed", 28f);
            WireField(air, "bankSensitivity", 1.8f);
            WireField(air, "maxBankAngle", 45f);
            WireField(air, "maxHealth", 200f);
            WireField(air, "bulletMultiplier", 1f);
            WireField(air, "rocketMultiplier", 2.5f);
            WireField(air, "explosionMultiplier", 2f);
            WireField(air, "generousHitRadius", 5.4f);
            WireField(air, "wreckSmokeVfxPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_WreckSmoke.prefab"));
            WireField(air, "crashExplosionVfxPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab"));

            int tris = CountMeshTriangles(root);
            Debug.Log($"[Phase3SetupBuilder] Created FighterJet_LowPoly.prefab (Procedural fallback, {tris} tris).");

            PrefabUtility.SaveAsPrefabAsset(root, JetPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void CreateBixiTurretPrefab()
        {
            Material darkMetalMat = CreateOrUpdateUrpMat("Assets/_Game/Materials/Turret_Tripod.mat", new Color(0.18f, 0.20f, 0.17f, 1f), 0.35f);

            GameObject root = new GameObject("BixiTurret");

            // Bunker shield wall positioned cleanly at floor level in front of AA mount
            GameObject protPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProtectionPrefabPath);
            if (protPrefab)
            {
                GameObject prot = (GameObject)PrefabUtility.InstantiatePrefab(protPrefab, root.transform);
                prot.name = "BunkerShield";
                prot.transform.localScale = new Vector3(1.9f, 1.8f, 1.3f);
                prot.transform.localPosition = new Vector3(0f, 0f, 1.15f);
                prot.transform.localRotation = Quaternion.identity;
            }

            // Solid AA pedestal base seated from ground y=0 up to y=1.02m where M2 tripod feet rest flush
            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = "AAPedestal";
            pedestal.transform.SetParent(root.transform, false);
            pedestal.transform.localPosition = new Vector3(0f, 0.51f, 0f);
            pedestal.transform.localScale = new Vector3(0.28f, 0.51f, 0.28f);
            pedestal.GetComponent<MeshRenderer>().sharedMaterial = darkMetalMat;

            // Pintle height (y = 1.48m): YawPivot stays at pintle center so tripod swivels horizontally without pitching
            GameObject yawPivot = new GameObject("YawPivot");
            yawPivot.transform.SetParent(root.transform, false);
            yawPivot.transform.localPosition = new Vector3(0f, 1.48f, 0f);

            GameObject m2Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(M2PrefabPath);
            const float m2Scale = 1.25f;

            if (m2Prefab)
            {
                // Non-pitching TripodBase built from M2_50cal: keep M2 legs + 1 pintle yoke, strip pitching Gun
                GameObject tripodHolder = (GameObject)PrefabUtility.InstantiatePrefab(m2Prefab, yawPivot.transform);
                PrefabUtility.UnpackPrefabInstance(tripodHolder, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                tripodHolder.name = "M2_TripodBase";
                tripodHolder.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                tripodHolder.transform.localScale = Vector3.one * m2Scale;
                tripodHolder.transform.localPosition = new Vector3(0f, -0.49f, 0f);
                Transform gunInTripod = FindChildRecursive(tripodHolder.transform, "Gun");
                if (gunInTripod)
                    UnityEngine.Object.DestroyImmediate(gunInTripod.gameObject);
                foreach (Collider c in tripodHolder.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
            }

            GameObject pitchPivot = new GameObject("PitchPivot");
            pitchPivot.transform.SetParent(yawPivot.transform, false);
            pitchPivot.transform.localPosition = Vector3.zero;

            Vector3 muzzleLocalPos = new Vector3(0f, 0.02f, 1.22f);
            Vector3 sightLocalPos = new Vector3(0f, 0.24f, -0.96f);

            if (m2Prefab)
            {
                // Extract ONLY the Gun sub-hierarchy (receiver, barrel, Bolt, Magazin, Slide, Trigger) into PitchPivot
                GameObject tempM2 = (GameObject)PrefabUtility.InstantiatePrefab(m2Prefab, pitchPivot.transform);
                PrefabUtility.UnpackPrefabInstance(tempM2, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                Transform gunPart = FindChildRecursive(tempM2.transform, "Gun");
                if (gunPart)
                {
                    gunPart.SetParent(pitchPivot.transform, false);
                    gunPart.name = "M2_GunAssembly";
                    gunPart.localPosition = Vector3.zero;
                    gunPart.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    gunPart.localScale = Vector3.one * m2Scale;

                    UnityEngine.Object.DestroyImmediate(tempM2);
                    foreach (Collider c in gunPart.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(c);

                    Bounds gb = CalculateBounds(gunPart.gameObject);
                    float yShift = gb.center.y - pitchPivot.transform.position.y;
                    gunPart.localPosition = new Vector3(0f, -yShift, 0f);
                    gb = CalculateBounds(gunPart.gameObject);

                    float relMaxY = gb.max.y - pitchPivot.transform.position.y;
                    float relCenterY = gb.center.y - pitchPivot.transform.position.y;
                    float relMaxZ = gb.max.z - pitchPivot.transform.position.z;
                    float relMinZ = gb.min.z - pitchPivot.transform.position.z;

                    muzzleLocalPos = new Vector3(0f, relCenterY + 0.04f, relMaxZ + 0.05f);
                    sightLocalPos = new Vector3(0f, relMaxY + 0.14f, relMinZ - 0.36f);
                    Debug.Log($"[Phase3SetupBuilder] M2 Gun bounds centered: min={gb.min}, max={gb.max}, muzzleLocal={muzzleLocalPos}, sightLocal={sightLocalPos}");
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(tempM2);
                }
            }

            GameObject muzzlePoint = new GameObject("MuzzlePoint");
            muzzlePoint.transform.SetParent(pitchPivot.transform, false);
            muzzlePoint.transform.localPosition = muzzleLocalPos;

            GameObject sightPoint = new GameObject("CameraSightPoint");
            sightPoint.transform.SetParent(pitchPivot.transform, false);
            sightPoint.transform.localPosition = sightLocalPos;

            GameObject dismountPoint = new GameObject("DismountPoint");
            dismountPoint.transform.SetParent(root.transform, false);
            dismountPoint.transform.localPosition = new Vector3(0f, 0.05f, -1.7f);

            EmplacementWeapon emp = root.AddComponent<EmplacementWeapon>();
            WireField(emp, "yawPivot", yawPivot.transform);
            WireField(emp, "pitchPivot", pitchPivot.transform);
            WireField(emp, "cameraSightPoint", sightPoint.transform);
            WireField(emp, "muzzlePoint", muzzlePoint.transform);
            WireField(emp, "dismountPoint", dismountPoint.transform);
            WireField(emp, "autoMountOnStart", true);
            WireField(emp, "minYaw", -75f);
            WireField(emp, "maxYaw", 75f);
            WireField(emp, "minPitch", -10f);
            WireField(emp, "maxPitch", 65f);
            WireField(emp, "fireRate", 11f);
            WireField(emp, "damagePerShot", 34f);
            WireField(emp, "maxRange", 650f);
            WireField(emp, "muzzleFlashPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab"));

            PrefabUtility.SaveAsPrefabAsset(root, BixiTurretPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void CreateAndChainLevelConfigs()
        {
            WeaponData akData = AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath);
            WeaponData pistolData = AssetDatabase.LoadAssetAtPath<WeaponData>(PistolDataPath);
            WeaponData rpgData = AssetDatabase.LoadAssetAtPath<WeaponData>(RpgDataPath);

            // Chain L2 -> L3
            LevelConfig l2 = AssetDatabase.LoadAssetAtPath<LevelConfig>(L2ConfigPath);
            if (l2)
            {
                l2.nextSceneName = "Level03_DroneDefense";
                EditorUtility.SetDirty(l2);
            }

            CreateOrUpdateLevelConfig(
                L3ConfigPath,
                "level_03",
                "LEVEL 3: DRONE SAVUNMASI",
                "Level03_DroneDefense",
                "Level04_HelicopterDown",
                LevelCameraPolicy.Toggleable,
                CameraViewMode.FirstPerson,
                new[] { akData, pistolData },
                0,
                "3 keşif dronunu vur ve üssü koru.",
                3,
                3f);

            CreateOrUpdateLevelConfig(
                L4ConfigPath,
                "level_04",
                "LEVEL 4: HELİKOPTER DÜŞÜRME",
                "Level04_HelicopterDown",
                "Level05_BixiAntiAir",
                LevelCameraPolicy.Toggleable,
                CameraViewMode.FirstPerson,
                new[] { rpgData, akData },
                0,
                "Düşman helikopterini kaçmadan düşür.",
                1,
                3f);

            CreateOrUpdateLevelConfig(
                L5ConfigPath,
                "level_05",
                "LEVEL 5: BIXI HAVA SAVUNMA",
                "Level05_BixiAntiAir",
                "",
                LevelCameraPolicy.Toggleable,
                CameraViewMode.FirstPerson,
                new[] { akData, pistolData },
                0,
                "Bixi uçaksavarla savaş uçaklarını düşür.",
                2,
                3f);

            AssetDatabase.SaveAssets();
        }

        private static void BuildLevel03()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(L3ConfigPath);
            GameObject audioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
            GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            GameObject muzzleVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab");
            GameObject trailVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_RocketTrail.prefab");
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab");
            WeaponData akData = AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath);
            WeaponData pistolData = AssetDatabase.LoadAssetAtPath<WeaponData>(PistolDataPath);

            SetupEnvironmentLighting(new Color(0.52f, 0.56f, 0.62f, 1f));
            PrefabUtility.InstantiatePrefab(audioPrefab);

            Material coverMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Sandbox_Cover.mat");
            Material roadMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Convoy_Road.mat");
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Desert_Ground.mat");

            GameObject env = new GameObject("Environment");
            CreateBox("DesertGround", env.transform, new Vector3(0f, -0.5f, 22f), new Vector3(170f, 1f, 150f), groundMat);
            CreateBox("OutpostPad", env.transform, new Vector3(0f, 0.02f, 0f), new Vector3(18f, 0.06f, 14f), roadMat);
            CreateBox("FrontParapet", env.transform, new Vector3(0f, 0.55f, 4.2f), new Vector3(12f, 1.1f, 0.7f), coverMat);

            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Buildings/Watchtower_001.prefab", env.transform, new Vector3(-9.5f, 0f, 5.5f), Quaternion.Euler(0f, 25f, 0f));
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Buildings/Barracks_001.prefab", env.transform, new Vector3(16f, 0f, 10f), Quaternion.Euler(0f, -55f, 0f));
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab", env.transform, new Vector3(-3.2f, 0f, 2.2f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 1.prefab", env.transform, new Vector3(-26f, 0f, 45f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/LowPolyEnvironment/Prefabs/Boulder 1.prefab", env.transform, new Vector3(22f, 0f, 36f), Quaternion.identity);

            // 3 Drone patrol splines at clear sky heights
            GameObject dronesRoot = new GameObject("Drones");
            SpawnDrone("Drone_01", dronePrefab, dronesRoot.transform, new[]
            {
                new Vector3(-16f, 9f, 22f),
                new Vector3(-4f, 11f, 24f),
                new Vector3(10f, 9.5f, 23f)
            }, 0.2f);

            SpawnDrone("Drone_02", dronePrefab, dronesRoot.transform, new[]
            {
                new Vector3(14f, 12f, 29f),
                new Vector3(0f, 14f, 27f),
                new Vector3(-15f, 11.5f, 31f)
            }, 0.45f);

            SpawnDrone("Drone_03", dronePrefab, dronesRoot.transform, new[]
            {
                new Vector3(-9f, 14.5f, 35f),
                new Vector3(4f, 16f, 33f),
                new Vector3(15f, 13.5f, 37f)
            }, 0.7f);

            GameObject player = InstantiatePlayerForLevel(new Vector3(0f, 0f, 0f), Quaternion.identity, muzzleVfx, trailVfx, explosionVfx);
            ConfigurePlayerLoadout(
                player,
                new[]
                {
                    new SlotSpec("Weapon_AK74", AkPrefabPath, akData, 1, new Vector3(0.24f, -0.22f, 0.45f), Vector3.zero, Vector3.one, new Vector3(0f, 0.05f, 0.55f)),
                    new SlotSpec("Weapon_M1911", PistolPrefabPath, pistolData, 2, new Vector3(0.22f, -0.20f, 0.42f), Vector3.zero, Vector3.one, new Vector3(0f, 0.04f, 0.25f))
                },
                startingMines: 0,
                explosionVfx: explosionVfx);

            GameObject missionGo = new GameObject("MissionManager");
            MissionManager mm = missionGo.AddComponent<MissionManager>();
            WireField(mm, "levelConfig", config);
            WireField(mm, "cameraController", player.GetComponent<CameraModeController>());
            WireField(mm, "inputSource", player.GetComponent<CombinedPlayerInputSource>());
            WireField(mm, "weaponController", player.GetComponent<WeaponController>());
            WireField(mm, "mineController", player.GetComponent<MinePlantingController>());

            BuildLevelHudAndTouchCanvas(player, mm);
            EditorSceneManager.SaveScene(scene, L3ScenePath);
        }

        private static void BuildLevel04()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(L4ConfigPath);
            GameObject audioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
            GameObject heliPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeliPrefabPath);
            GameObject muzzleVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab");
            GameObject trailVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_RocketTrail.prefab");
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab");
            GameObject wreckSmokeVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_WreckSmoke.prefab");
            WeaponData rpgData = AssetDatabase.LoadAssetAtPath<WeaponData>(RpgDataPath);
            WeaponData akData = AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath);

            SetupEnvironmentLighting(new Color(0.46f, 0.50f, 0.56f, 1f));
            PrefabUtility.InstantiatePrefab(audioPrefab);

            Material coverMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Sandbox_Cover.mat");
            Material roadMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Convoy_Road.mat");
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Desert_Ground.mat");

            GameObject env = new GameObject("Environment");
            CreateBox("CanyonGround", env.transform, new Vector3(0f, -0.5f, 36f), new Vector3(220f, 1f, 200f), groundMat);
            CreateBox("FiringRidge", env.transform, new Vector3(0f, 2.0f, -2f), new Vector3(20f, 4.0f, 12f), coverMat);
            CreateBox("RidgeFloorStrip", env.transform, new Vector3(0f, 4.01f, -2f), new Vector3(18f, 0.04f, 10f), roadMat);

            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Barrier_006.prefab", env.transform, new Vector3(0f, 4f, 2.8f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Buildings/Radiostation_001.prefab", env.transform, new Vector3(-34f, 0f, 52f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 1.prefab", env.transform, new Vector3(36f, 0f, 64f), Quaternion.Euler(0f, -35f, 0f));

            // Wide helicopter spline sweeping across valley (slow enough for mobile RPG lead, high enough to crash dramatically)
            SplineContainer heliSpline = CreateFlightSpline("HelicopterSpline", closed: false, new[]
            {
                new Vector3(-78f, 22f, 46f),
                new Vector3(-34f, 24f, 38f),
                new Vector3(4f, 23f, 34f),
                new Vector3(42f, 25f, 40f),
                new Vector3(88f, 27f, 54f),
                new Vector3(135f, 29f, 68f)
            });

            GameObject heliGo = heliPrefab
                ? (GameObject)PrefabUtility.InstantiatePrefab(heliPrefab)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);
            heliGo.name = "Target_Helicopter_001";

            // Ensure Helicopter collider covers fuselage generously
            if (heliGo.GetComponentInChildren<Collider>() == null)
            {
                BoxCollider bc = heliGo.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 1.8f, 0f);
                bc.size = new Vector3(4.2f, 3.6f, 10.5f);
            }

            Transform bladeMain = FindChildRecursive(heliGo.transform, "Blade_001");
            Transform bladeTail = FindChildRecursive(heliGo.transform, "Blade_002");

            AirTarget heliAir = heliGo.AddComponent<AirTarget>();
            WireField(heliAir, "targetDisplayName", "Düşman Helikopteri");
            WireField(heliAir, "movementMode", (int)AirMovementMode.SplineFlight);
            WireField(heliAir, "endOfPathBehavior", (int)AirEndBehavior.EscapeAndFail);
            WireField(heliAir, "splineContainer", heliSpline);
            WireField(heliAir, "startNormalizedT", 0.08f);
            WireField(heliAir, "speed", 11.5f);
            WireField(heliAir, "bankSensitivity", 1.5f);
            WireField(heliAir, "maxBankAngle", 32f);
            WireField(heliAir, "maxHealth", 260f);
            WireField(heliAir, "bulletMultiplier", 1f);
            WireField(heliAir, "rocketMultiplier", 2.4f); // 1 direct RPG (120 * 2.4 = 288) knocks down Helicopter cleanly, or sustained AK fire
            WireField(heliAir, "explosionMultiplier", 2.2f);
            WireField(heliAir, "generousHitRadius", 3.6f);
            WireField(heliAir, "wreckSmokeVfxPrefab", wreckSmokeVfx);
            WireField(heliAir, "crashExplosionVfxPrefab", explosionVfx);

            List<AirTarget.RotorSpinEntry> rotors = new List<AirTarget.RotorSpinEntry>();
            if (bladeMain)
                rotors.Add(new AirTarget.RotorSpinEntry { rotor = bladeMain, localAxis = Vector3.up, degreesPerSecond = 1150f });
            if (bladeTail)
                rotors.Add(new AirTarget.RotorSpinEntry { rotor = bladeTail, localAxis = Vector3.right, degreesPerSecond = 1480f });
            WireRotors(heliAir, rotors.ToArray());

            Debug.Log($"[Phase3SetupBuilder] Helicopter_001 rotor separation: Main={(bladeMain ? bladeMain.name : "NONE")}, Tail={(bladeTail ? bladeTail.name : "NONE")}");

            GameObject player = InstantiatePlayerForLevel(new Vector3(0f, 4.0f, -0.5f), Quaternion.identity, muzzleVfx, trailVfx, explosionVfx);
            ConfigurePlayerLoadout(
                player,
                new[]
                {
                    new SlotSpec("Weapon_RPG7", RpgPrefabPath, rpgData, 1, new Vector3(0.24f, -0.22f, 0.42f), Vector3.zero, Vector3.one, new Vector3(0f, 0.05f, 0.72f)),
                    new SlotSpec("Weapon_AK74", AkPrefabPath, akData, 2, new Vector3(0.24f, -0.22f, 0.45f), Vector3.zero, Vector3.one, new Vector3(0f, 0.05f, 0.55f))
                },
                startingMines: 0,
                explosionVfx: explosionVfx);

            GameObject missionGo = new GameObject("MissionManager");
            MissionManager mm = missionGo.AddComponent<MissionManager>();
            WireField(mm, "levelConfig", config);
            WireField(mm, "cameraController", player.GetComponent<CameraModeController>());
            WireField(mm, "inputSource", player.GetComponent<CombinedPlayerInputSource>());
            WireField(mm, "weaponController", player.GetComponent<WeaponController>());
            WireField(mm, "mineController", player.GetComponent<MinePlantingController>());

            BuildLevelHudAndTouchCanvas(player, mm);
            EditorSceneManager.SaveScene(scene, L4ScenePath);
        }

        private static void BuildLevel05()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(L5ConfigPath);
            GameObject audioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
            GameObject jetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(JetPrefabPath);
            GameObject turretPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BixiTurretPrefabPath);
            GameObject muzzleVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_MuzzleFlash.prefab");
            GameObject trailVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_RocketTrail.prefab");
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/VFX/VFX_Explosion.prefab");
            WeaponData akData = AssetDatabase.LoadAssetAtPath<WeaponData>(AkDataPath);
            WeaponData pistolData = AssetDatabase.LoadAssetAtPath<WeaponData>(PistolDataPath);

            SetupEnvironmentLighting(new Color(0.50f, 0.54f, 0.62f, 1f));
            PrefabUtility.InstantiatePrefab(audioPrefab);

            Material coverMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Sandbox_Cover.mat");
            Material roadMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Convoy_Road.mat");
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Desert_Ground.mat");

            GameObject env = new GameObject("Environment");
            CreateBox("AirspaceGround", env.transform, new Vector3(0f, -0.5f, 80f), new Vector3(520f, 1f, 520f), groundMat);
            CreateBox("AAPositionPad", env.transform, new Vector3(0f, 1.5f, 0f), new Vector3(14f, 3.0f, 12f), coverMat);
            CreateBox("AAPositionFloor", env.transform, new Vector3(0f, 3.01f, 0f), new Vector3(12f, 0.04f, 10f), roadMat);

            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Buildings/Watchtower_001.prefab", env.transform, new Vector3(-14f, 0f, 14f), Quaternion.Euler(0f, 35f, 0f));
            InstantiateProp("Assets/ThirdParty/Military_Free/Prefabs/Decorations/Box_003.prefab", env.transform, new Vector3(-2.6f, 3.0f, -0.4f), Quaternion.identity);
            InstantiateProp("Assets/ThirdParty/LowPolyEnvironment/Prefabs/Cliff 1.prefab", env.transform, new Vector3(45f, 0f, 95f), Quaternion.Euler(0f, -25f, 0f));

            // Player starts right behind the Bixi mount; EmplacementWeapon auto-mounts on Start
            GameObject player = InstantiatePlayerForLevel(new Vector3(0f, 3.0f, -1.5f), Quaternion.identity, muzzleVfx, trailVfx, explosionVfx);
            ConfigurePlayerLoadout(
                player,
                new[]
                {
                    new SlotSpec("Weapon_AK74", AkPrefabPath, akData, 1, new Vector3(0.24f, -0.22f, 0.45f), Vector3.zero, Vector3.one, new Vector3(0f, 0.05f, 0.55f)),
                    new SlotSpec("Weapon_M1911", PistolPrefabPath, pistolData, 2, new Vector3(0.22f, -0.20f, 0.42f), Vector3.zero, Vector3.one, new Vector3(0f, 0.04f, 0.25f))
                },
                startingMines: 0,
                explosionVfx: explosionVfx);

            // Spawn Bixi AA Turret on AA pad facing +Z
            GameObject turret = (GameObject)PrefabUtility.InstantiatePrefab(turretPrefab);
            turret.transform.SetPositionAndRotation(new Vector3(0f, 3.0f, 0.2f), Quaternion.identity);

            // Long dramatic fighter jet airspace passes across front hemisphere
            SplineContainer jetSpline1 = CreateFlightSpline("JetSpline_01", closed: false, new[]
            {
                new Vector3(-190f, 44f, 110f),
                new Vector3(-85f, 38f, 90f),
                new Vector3(0f, 34f, 78f),
                new Vector3(95f, 40f, 94f),
                new Vector3(230f, 48f, 130f),
                new Vector3(380f, 56f, 175f)
            });

            SplineContainer jetSpline2 = CreateFlightSpline("JetSpline_02", closed: false, new[]
            {
                new Vector3(260f, 52f, 145f),
                new Vector3(135f, 44f, 115f),
                new Vector3(10f, 38f, 96f),
                new Vector3(-100f, 42f, 110f),
                new Vector3(-250f, 50f, 150f),
                new Vector3(-410f, 58f, 195f)
            });

            GameObject jetsRoot = new GameObject("FighterJets");
            GameObject jet1 = (GameObject)PrefabUtility.InstantiatePrefab(jetPrefab, jetsRoot.transform);
            jet1.name = "FighterJet_01";
            AirTarget j1Air = jet1.GetComponent<AirTarget>();
            WireField(j1Air, "targetDisplayName", "Savaş Uçağı 1");
            WireField(j1Air, "splineContainer", jetSpline1);
            WireField(j1Air, "startNormalizedT", 0.04f);
            WireField(j1Air, "speed", 24f);

            GameObject jet2 = (GameObject)PrefabUtility.InstantiatePrefab(jetPrefab, jetsRoot.transform);
            jet2.name = "FighterJet_02";
            AirTarget j2Air = jet2.GetComponent<AirTarget>();
            WireField(j2Air, "targetDisplayName", "Savaş Uçağı 2");
            WireField(j2Air, "splineContainer", jetSpline2);
            WireField(j2Air, "startNormalizedT", 0.02f);
            WireField(j2Air, "speed", 24f);

            GameObject missionGo = new GameObject("MissionManager");
            MissionManager mm = missionGo.AddComponent<MissionManager>();
            WireField(mm, "levelConfig", config);
            WireField(mm, "cameraController", player.GetComponent<CameraModeController>());
            WireField(mm, "inputSource", player.GetComponent<CombinedPlayerInputSource>());
            WireField(mm, "weaponController", player.GetComponent<WeaponController>());
            WireField(mm, "mineController", player.GetComponent<MinePlantingController>());

            BuildLevelHudAndTouchCanvas(player, mm);
            EditorSceneManager.SaveScene(scene, L5ScenePath);
        }

        private static void SpawnDrone(string name, GameObject dronePrefab, Transform parent, Vector3[] patrolPoints, float startT)
        {
            SplineContainer spline = CreateFlightSpline($"{name}_Spline", closed: false, patrolPoints);
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(dronePrefab, parent);
            go.name = name;
            AirTarget air = go.GetComponent<AirTarget>();
            WireField(air, "splineContainer", spline);
            WireField(air, "startNormalizedT", startT);
        }

        private static SplineContainer CreateFlightSpline(string name, bool closed, Vector3[] worldPoints)
        {
            GameObject splineGo = new GameObject(name);
            SplineContainer container = splineGo.AddComponent<SplineContainer>();
            Spline spline = container.Spline;
            spline.Clear();
            spline.Closed = closed;

            for (int i = 0; i < worldPoints.Length; i++)
            {
                BezierKnot knot = new BezierKnot(new float3(worldPoints[i].x, worldPoints[i].y, worldPoints[i].z));
                spline.Add(knot, TangentMode.AutoSmooth);
            }

            return container;
        }

        private static GameObject InstantiatePlayerForLevel(
            Vector3 pos,
            Quaternion rot,
            GameObject muzzleVfx,
            GameObject trailVfx,
            GameObject explosionVfx)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            player.transform.SetPositionAndRotation(pos, rot);

            if (!player.TryGetComponent<MinePlantingController>(out MinePlantingController mineCtrl))
                mineCtrl = player.AddComponent<MinePlantingController>();
            WireField(mineCtrl, "inputSourceBehaviour", player.GetComponent<CombinedPlayerInputSource>());
            WireField(mineCtrl, "weaponSwitcher", player.GetComponent<WeaponSwitcher>());
            WireField(mineCtrl, "cameraController", player.GetComponent<CameraModeController>());
            WireField(mineCtrl, "playerMotor", player.GetComponent<PlayerMotor>());
            WireField(mineCtrl, "explosionVfxPrefab", explosionVfx);

            WeaponController wc = player.GetComponent<WeaponController>();
            WireField(wc, "muzzleFlashPrefab", muzzleVfx);
            WireField(wc, "rocketTrailPrefab", trailVfx);
            WireField(wc, "rocketExplosionPrefab", explosionVfx);

            return player;
        }

        private struct SlotSpec
        {
            public string Name;
            public string PrefabPath;
            public WeaponData Data;
            public int Slot;
            public Vector3 EquipPos;
            public Vector3 EquipEuler;
            public Vector3 ModelScale;
            public Vector3 MuzzlePos;

            public SlotSpec(string name, string prefabPath, WeaponData data, int slot, Vector3 equipPos, Vector3 equipEuler, Vector3 modelScale, Vector3 muzzlePos)
            {
                Name = name;
                PrefabPath = prefabPath;
                Data = data;
                Slot = slot;
                EquipPos = equipPos;
                EquipEuler = equipEuler;
                ModelScale = modelScale;
                MuzzlePos = muzzlePos;
            }
        }

        private static void ConfigurePlayerLoadout(GameObject player, SlotSpec[] specs, int startingMines, GameObject explosionVfx)
        {
            Transform holder = player.transform.Find("CameraPivot/WeaponHolder");
            if (!holder)
                return;

            if (PrefabUtility.IsPartOfPrefabInstance(player))
                PrefabUtility.UnpackPrefabInstance(player, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);

            for (int i = holder.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(holder.GetChild(i).gameObject);

            WeaponSwitcher switcher = player.GetComponent<WeaponSwitcher>();
            SerializedObject swSo = new SerializedObject(switcher);
            SerializedProperty listProp = swSo.FindProperty("weapons");
            listProp.ClearArray();

            for (int i = 0; i < specs.Length; i++)
            {
                SlotSpec s = specs[i];
                GameObject slotGo = new GameObject(s.Name);
                slotGo.transform.SetParent(holder, false);
                slotGo.transform.localPosition = s.EquipPos;
                slotGo.transform.localRotation = Quaternion.Euler(s.EquipEuler);

                WeaponItem item = slotGo.AddComponent<WeaponItem>();
                GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(s.PrefabPath);
                if (modelPrefab)
                {
                    GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, slotGo.transform);
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;
                    model.transform.localScale = s.ModelScale;
                    foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(c);

                    Bounds b = CalculateBounds(model);
                    if (b.size.x > b.size.z * 1.4f)
                        model.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                }

                GameObject muzzle = new GameObject("MuzzlePoint");
                muzzle.transform.SetParent(slotGo.transform, false);
                muzzle.transform.localPosition = s.MuzzlePos;

                item.Configure(s.Data.weaponId, s.Data.displayName, s.Data.category, s.Slot, s.EquipPos, s.EquipEuler, s.Data, muzzle.transform);
                WireField(item, "weaponData", s.Data);
                WireField(item, "muzzlePoint", muzzle.transform);

                listProp.InsertArrayElementAtIndex(i);
                listProp.GetArrayElementAtIndex(i).objectReferenceValue = item;
            }
            swSo.ApplyModifiedPropertiesWithoutUndo();

            MinePlantingController mineCtrl = player.GetComponent<MinePlantingController>();
            if (mineCtrl)
            {
                WireField(mineCtrl, "startingMines", startingMines);
                WireField(mineCtrl, "explosionVfxPrefab", explosionVfx);
            }
        }

        private static void BuildLevelHudAndTouchCanvas(GameObject playerGo, MissionManager missionManager)
        {
            foreach (EventSystem existing in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(c.gameObject);

            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            GameObject canvasGo = new GameObject("GameHudCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            GameObject safeRoot = CreateUiRect("SafeAreaRoot", canvasGo.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            // Touch Controls
            GameObject touchRoot = CreateUiRect("TouchControlsRoot", safeRoot.transform);
            StretchFull(touchRoot.GetComponent<RectTransform>());
            TouchInputSource touchInput = touchRoot.AddComponent<TouchInputSource>();

            GameObject lookGo = CreateUiRect("TouchLookArea", touchRoot.transform);
            RectTransform lookRt = lookGo.GetComponent<RectTransform>();
            lookRt.anchorMin = new Vector2(0.45f, 0f);
            lookRt.anchorMax = new Vector2(1f, 1f);
            lookRt.offsetMin = Vector2.zero;
            lookRt.offsetMax = Vector2.zero;
            Image lookImg = lookGo.AddComponent<Image>();
            lookImg.color = new Color(0f, 0f, 0f, 0f);
            lookImg.raycastTarget = true;
            TouchLookArea lookArea = lookGo.AddComponent<TouchLookArea>();

            GameObject joyBg = CreateUiRect("VirtualJoystick", touchRoot.transform);
            RectTransform joyRt = joyBg.GetComponent<RectTransform>();
            joyRt.anchorMin = Vector2.zero;
            joyRt.anchorMax = Vector2.zero;
            joyRt.pivot = new Vector2(0.5f, 0.5f);
            joyRt.anchoredPosition = new Vector2(210f, 210f);
            joyRt.sizeDelta = new Vector2(240f, 240f);
            Image joyBgImg = joyBg.AddComponent<Image>();
            joyBgImg.color = new Color(1f, 1f, 1f, 0.16f);
            joyBgImg.raycastTarget = true;

            GameObject joyHandle = CreateUiRect("Handle", joyBg.transform);
            RectTransform handleRt = joyHandle.GetComponent<RectTransform>();
            handleRt.anchorMin = new Vector2(0.5f, 0.5f);
            handleRt.anchorMax = new Vector2(0.5f, 0.5f);
            handleRt.pivot = new Vector2(0.5f, 0.5f);
            handleRt.sizeDelta = new Vector2(96f, 96f);
            Image handleImg = joyHandle.AddComponent<Image>();
            handleImg.color = new Color(1f, 1f, 1f, 0.55f);
            handleImg.raycastTarget = false;
            VirtualJoystick joystick = joyBg.AddComponent<VirtualJoystick>();
            WireField(joystick, "background", joyRt);
            WireField(joystick, "handle", handleRt);

            TouchButton fireBtn = CreateTouchButton("FireButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-190f, 210f), new Vector2(180f, 180f), "FIRE", new Color(0.9f, 0.25f, 0.2f, 0.45f), true);
            TouchButton aimBtn = CreateTouchButton("AimButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-390f, 230f), new Vector2(130f, 130f), "ADS", new Color(0.2f, 0.55f, 0.9f, 0.4f), false);
            TouchButton reloadBtn = CreateTouchButton("ReloadButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-370f, 385f), new Vector2(120f, 100f), "RELOAD", new Color(0.25f, 0.25f, 0.25f, 0.45f), false);
            TouchButton crouchBtn = CreateTouchButton("CrouchButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-190f, 420f), new Vector2(125f, 100f), "CROUCH", new Color(0.25f, 0.25f, 0.25f, 0.45f), false);
            TouchButton detonateBtn = CreateTouchButton("DetonateButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-370f, 520f), new Vector2(165f, 105f), "PATLAT", new Color(0.95f, 0.48f, 0.1f, 0.8f), false);
            detonateBtn.gameObject.SetActive(false);

            TouchButton interactBtn = CreateTouchButton("InteractButton", touchRoot.transform, new Vector2(1f, 0f), new Vector2(-190f, 560f), new Vector2(175f, 95f), "MEVZİ / ÇIK", new Color(0.18f, 0.65f, 0.42f, 0.82f), false);
            interactBtn.gameObject.SetActive(false);

            TouchButton switchBtn = CreateTouchButton("SwitchWeaponButton", touchRoot.transform, new Vector2(1f, 1f), new Vector2(-150f, -150f), new Vector2(160f, 80f), "SWITCH", new Color(0.2f, 0.2f, 0.22f, 0.55f), false);
            TouchButton camBtn = CreateTouchButton("CameraToggleButton", touchRoot.transform, new Vector2(0f, 1f), new Vector2(150f, -140f), new Vector2(160f, 75f), "FPS/TPS", new Color(0.2f, 0.2f, 0.22f, 0.55f), false);

            WireField(touchInput, "touchControlsRoot", touchRoot);
            WireField(touchInput, "moveJoystick", joystick);
            WireField(touchInput, "touchLookArea", lookArea);
            WireField(touchInput, "fireButton", fireBtn);
            WireField(touchInput, "aimButton", aimBtn);
            WireField(touchInput, "reloadButton", reloadBtn);
            WireField(touchInput, "crouchButton", crouchBtn);
            WireField(touchInput, "detonateButton", detonateBtn);
            WireField(touchInput, "interactButton", interactBtn);
            WireField(touchInput, "switchWeaponButton", switchBtn);
            WireField(touchInput, "cameraToggleButton", camBtn);

            CombinedPlayerInputSource combined = playerGo.GetComponent<CombinedPlayerInputSource>();
            WireField(combined, "touchInput", touchInput);

            // Gameplay HUD
            GameObject hudRoot = CreateUiRect("GameplayHUD", safeRoot.transform);
            StretchFull(hudRoot.GetComponent<RectTransform>());
            PlayerHudController hudCtrl = hudRoot.AddComponent<PlayerHudController>();

            GameObject crosshair = CreateUiRect("CrosshairRoot", hudRoot.transform);
            RectTransform chRt = crosshair.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0.5f, 0.5f);
            chRt.anchorMax = new Vector2(0.5f, 0.5f);
            chRt.pivot = new Vector2(0.5f, 0.5f);
            chRt.sizeDelta = new Vector2(26f, 26f);
            CreateCrosshairTick("Top", chRt, new Vector2(0.5f, 1f), new Vector2(2f, 8f), Color.white);
            CreateCrosshairTick("Bottom", chRt, new Vector2(0.5f, 0f), new Vector2(2f, 8f), Color.white);
            CreateCrosshairTick("Left", chRt, new Vector2(0f, 0.5f), new Vector2(8f, 2f), Color.white);
            CreateCrosshairTick("Right", chRt, new Vector2(1f, 0.5f), new Vector2(8f, 2f), Color.white);

            GameObject hitGo = CreateUiRect("Hitmarker", crosshair.transform);
            RectTransform hitRt = hitGo.GetComponent<RectTransform>();
            hitRt.anchorMin = new Vector2(0.5f, 0.5f);
            hitRt.anchorMax = new Vector2(0.5f, 0.5f);
            hitRt.sizeDelta = new Vector2(14f, 14f);
            hitRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image hitImg = hitGo.AddComponent<Image>();
            hitImg.color = new Color(1f, 0.25f, 0.2f, 0.95f);
            hitImg.raycastTarget = false;

            TMP_Text camText = CreateHudText("CameraModeText", hudRoot.transform, new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(360f, 44f), "CAM: FPS", 26f, TextAlignmentOptions.TopLeft, new Color(0.95f, 0.9f, 0.3f, 1f));
            TMP_Text weaponText = CreateHudText("WeaponNameText", hudRoot.transform, new Vector2(1f, 0f), new Vector2(-24f, 76f), new Vector2(440f, 42f), "WEAPON", 26f, TextAlignmentOptions.BottomRight, Color.white);
            TMP_Text ammoText = CreateHudText("AmmoText", hudRoot.transform, new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(460f, 52f), "0 / 0", 32f, TextAlignmentOptions.BottomRight, new Color(1f, 0.88f, 0.25f, 1f));

            WireField(hudCtrl, "weaponController", playerGo.GetComponent<WeaponController>());
            WireField(hudCtrl, "weaponSwitcher", playerGo.GetComponent<WeaponSwitcher>());
            WireField(hudCtrl, "cameraController", playerGo.GetComponent<CameraModeController>());
            WireField(hudCtrl, "playerMotor", playerGo.GetComponent<PlayerMotor>());
            WireField(hudCtrl, "mineController", playerGo.GetComponent<MinePlantingController>());
            WireField(hudCtrl, "crosshairRoot", chRt);
            WireField(hudCtrl, "hitmarkerGraphic", hitImg);
            WireField(hudCtrl, "weaponNameText", weaponText);
            WireField(hudCtrl, "ammoText", ammoText);
            WireField(hudCtrl, "cameraModeText", camText);

            // Mission HUD Bar + Overheat Gauge + Result Panel
            GameObject missionHudGo = CreateUiRect("MissionHUD", safeRoot.transform);
            StretchFull(missionHudGo.GetComponent<RectTransform>());
            MissionHudController missionHud = missionHudGo.AddComponent<MissionHudController>();

            GameObject topBar = CreateUiRect("TopObjectiveBar", missionHudGo.transform);
            RectTransform barRt = topBar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.5f, 1f);
            barRt.anchorMax = new Vector2(0.5f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = new Vector2(0f, -18f);
            barRt.sizeDelta = new Vector2(760f, 96f);
            Image barBg = topBar.AddComponent<Image>();
            barBg.color = new Color(0.06f, 0.08f, 0.1f, 0.72f);
            barBg.raycastTarget = false;

            TMP_Text titleTxt = CreateHudText("MissionTitle", topBar.transform, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(720f, 34f), "MISSION", 22f, TextAlignmentOptions.Top, new Color(0.95f, 0.82f, 0.28f, 1f));
            TMP_Text progTxt = CreateHudText("ObjectiveProgress", topBar.transform, new Vector2(0f, 0f), new Vector2(22f, 12f), new Vector2(300f, 38f), "HEDEFLER: 0 / 0", 24f, TextAlignmentOptions.BottomLeft, Color.white);
            TMP_Text resTxt = CreateHudText("ResourceText", topBar.transform, new Vector2(1f, 0f), new Vector2(-22f, 12f), new Vector2(400f, 38f), string.Empty, 22f, TextAlignmentOptions.BottomRight, new Color(0.8f, 0.94f, 1f, 1f));

            // Overheat bar for mounted AA emplacement (shown only while mounted)
            GameObject heatRoot = CreateUiRect("HeatBarRoot", missionHudGo.transform);
            RectTransform heatRootRt = heatRoot.GetComponent<RectTransform>();
            heatRootRt.anchorMin = new Vector2(0.5f, 0f);
            heatRootRt.anchorMax = new Vector2(0.5f, 0f);
            heatRootRt.pivot = new Vector2(0.5f, 0f);
            heatRootRt.anchoredPosition = new Vector2(0f, 90f);
            heatRootRt.sizeDelta = new Vector2(360f, 22f);
            Image heatBg = heatRoot.AddComponent<Image>();
            heatBg.color = new Color(0.08f, 0.08f, 0.10f, 0.8f);
            heatBg.raycastTarget = false;

            GameObject heatFillGo = CreateUiRect("HeatBarFill", heatRoot.transform);
            StretchFull(heatFillGo.GetComponent<RectTransform>());
            Image heatFill = heatFillGo.AddComponent<Image>();
            heatFill.color = new Color(0.95f, 0.78f, 0.18f, 1f);
            heatFill.type = Image.Type.Filled;
            heatFill.fillMethod = Image.FillMethod.Horizontal;
            heatFill.fillAmount = 0f;
            heatFill.raycastTarget = false;
            heatRoot.SetActive(false);

            TMP_Text promptTxt = CreateHudText("InteractionPromptText", missionHudGo.transform, new Vector2(0.5f, 0f), new Vector2(0f, 126f), new Vector2(480f, 40f), "[E] MEVZİ", 24f, TextAlignmentOptions.Center, new Color(0.45f, 0.96f, 0.65f, 1f));
            promptTxt.gameObject.SetActive(false);

            GameObject panelGo = CreateUiRect("ResultPanel", missionHudGo.transform);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.sizeDelta = new Vector2(680f, 360f);
            Image panelBg = panelGo.AddComponent<Image>();
            panelBg.color = new Color(0.05f, 0.07f, 0.09f, 0.92f);

            TMP_Text resTitle = CreateHudText("ResultTitle", panelGo.transform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(620f, 64f), "GÖREV TAMAMLANDI", 40f, TextAlignmentOptions.Center, Color.white);
            TMP_Text resReason = CreateHudText("ResultReason", panelGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(600f, 96f), string.Empty, 24f, TextAlignmentOptions.Center, new Color(0.9f, 0.9f, 0.9f, 1f));

            Button restartBtn = CreateMenuButton("RestartButton", panelGo.transform, new Vector2(-150f, -105f), new Vector2(240f, 72f), "TEKRAR DENE", new Color(0.25f, 0.45f, 0.78f, 1f));
            Button nextBtn = CreateMenuButton("NextLevelButton", panelGo.transform, new Vector2(150f, -105f), new Vector2(240f, 72f), "SONRAKİ BÖLÜM", new Color(0.22f, 0.65f, 0.35f, 1f));
            panelGo.SetActive(false);

            WireField(missionHud, "missionManager", missionManager);
            WireField(missionHud, "mineController", playerGo.GetComponent<MinePlantingController>());
            WireField(missionHud, "weaponController", playerGo.GetComponent<WeaponController>());
            WireField(missionHud, "missionTitleText", titleTxt);
            WireField(missionHud, "objectiveProgressText", progTxt);
            WireField(missionHud, "resourceText", resTxt);
            WireField(missionHud, "heatBarRoot", heatRoot);
            WireField(missionHud, "heatBarFill", heatFill);
            WireField(missionHud, "interactionPromptText", promptTxt);
            WireField(missionHud, "resultPanel", panelGo);
            WireField(missionHud, "resultTitleText", resTitle);
            WireField(missionHud, "resultReasonText", resReason);
            WireField(missionHud, "restartButton", restartBtn);
            WireField(missionHud, "nextLevelButton", nextBtn);
        }

        private static void UpdateBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(L1ScenePath, true),
                new EditorBuildSettingsScene(L2ScenePath, true),
                new EditorBuildSettingsScene(L3ScenePath, true),
                new EditorBuildSettingsScene(L4ScenePath, true),
                new EditorBuildSettingsScene(L5ScenePath, true),
                new EditorBuildSettingsScene(SandboxScenePath, true)
            };
        }

        private static void VerifyAllBuildScenes()
        {
            string[] scenes = { L1ScenePath, L2ScenePath, L3ScenePath, L4ScenePath, L5ScenePath, SandboxScenePath };
            int totalMissing = 0;
            int totalMagenta = 0;

            foreach (string path in scenes)
            {
                Scene s = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int missing = 0;
                int magenta = 0;
                foreach (GameObject root in s.GetRootGameObjects())
                {
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                        if (t.TryGetComponent<Renderer>(out Renderer r) && !(r is ParticleSystemRenderer))
                        {
                            foreach (Material m in r.sharedMaterials)
                            {
                                if (!m || m.shader.name == "Hidden/InternalErrorShader")
                                    magenta++;
                            }
                        }
                    }
                }
                totalMissing += missing;
                totalMagenta += magenta;
                Debug.Log($"[Phase3Verify] Scene={path}, MissingScripts={missing}, MagentaSlots={magenta}");
            }

            if (totalMissing > 0 || totalMagenta > 0)
                throw new Exception($"Scene verification failed! Missing={totalMissing}, Magenta={totalMagenta}");
        }

        private static Mesh BuildLowPolyDroneHullMesh()
        {
            Mesh m = new Mesh { name = "Mesh_Drone_Hull" };
            // Clean tapered 6-sided central pod
            float rTop = 0.26f;
            float rMid = 0.38f;
            Vector3[] verts =
            {
                // Top hexagon ring (0..5)
                new Vector3(0, 0.14f, rTop * 1.4f),
                new Vector3(rTop * 0.9f, 0.14f, rTop * 0.5f),
                new Vector3(rTop * 0.9f, 0.14f, -rTop * 0.6f),
                new Vector3(0, 0.14f, -rTop * 1.2f),
                new Vector3(-rTop * 0.9f, 0.14f, -rTop * 0.6f),
                new Vector3(-rTop * 0.9f, 0.14f, rTop * 0.5f),
                // Mid hexagon ring (6..11)
                new Vector3(0, 0.02f, rMid * 1.45f),
                new Vector3(rMid * 0.95f, 0.02f, rMid * 0.55f),
                new Vector3(rMid * 0.95f, 0.02f, -rMid * 0.65f),
                new Vector3(0, 0.02f, -rMid * 1.25f),
                new Vector3(-rMid * 0.95f, 0.02f, -rMid * 0.65f),
                new Vector3(-rMid * 0.95f, 0.02f, rMid * 0.55f),
                // Bottom cap center & top cap center
                new Vector3(0, 0.16f, 0f),  // 12
                new Vector3(0, -0.14f, 0f)  // 13
            };

            List<int> tris = new List<int>();
            for (int i = 0; i < 6; i++)
            {
                int next = (i + 1) % 6;
                // Top fan
                tris.Add(12); tris.Add(i); tris.Add(next);
                // Upper bevel
                tris.Add(i); tris.Add(6 + i); tris.Add(6 + next);
                tris.Add(i); tris.Add(6 + next); tris.Add(next);
                // Bottom cone
                tris.Add(13); tris.Add(6 + next); tris.Add(6 + i);
            }

            m.vertices = verts;
            m.triangles = tris.ToArray();
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildFlatBladeMesh(float length, float width)
        {
            Mesh m = new Mesh { name = "Mesh_RotorBlade" };
            float hl = length * 0.5f;
            float hw = width * 0.5f;
            Vector3[] verts =
            {
                new Vector3(-hl, 0f, -hw),
                new Vector3(hl, 0f, -hw),
                new Vector3(hl, 0f, hw),
                new Vector3(-hl, 0f, hw)
            };
            int[] tris = { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildLowPolyFighterJetMesh()
        {
            Mesh m = new Mesh { name = "Mesh_FighterJet" };
            // Sleek angular faceted fighter fuselage (~6m half-length, nose +Z)
            Vector3 nose = new Vector3(0f, -0.08f, 6.2f);
            Vector3 tailCenter = new Vector3(0f, 0.1f, -5.8f);

            Vector3 fTop = new Vector3(0f, 0.55f, 2.8f);
            Vector3 fRight = new Vector3(0.75f, 0f, 2.8f);
            Vector3 fBot = new Vector3(0f, -0.52f, 2.8f);
            Vector3 fLeft = new Vector3(-0.75f, 0f, 2.8f);

            Vector3 rTop = new Vector3(0f, 0.62f, -4.6f);
            Vector3 rRight = new Vector3(0.82f, 0.05f, -4.6f);
            Vector3 rBot = new Vector3(0f, -0.45f, -4.6f);
            Vector3 rLeft = new Vector3(-0.82f, 0.05f, -4.6f);

            Vector3[] verts = { nose, fTop, fRight, fBot, fLeft, rTop, rRight, rBot, rLeft, tailCenter };
            int[] tris =
            {
                // Nose cone
                0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4,
                // Main fuselage sides
                1, 2, 6, 1, 6, 5,
                2, 3, 7, 2, 7, 6,
                3, 4, 8, 3, 8, 7,
                4, 1, 5, 4, 5, 8,
                // Tail exhaust cone
                9, 5, 6, 9, 6, 7, 9, 7, 8, 9, 8, 5
            };

            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildSweptWingPairMesh()
        {
            Mesh m = new Mesh { name = "Mesh_FighterJet_Wings" };
            Vector3[] verts =
            {
                // Left swept main wing (0..3) top + (4..7) bottom
                new Vector3(-0.55f, 0.12f, 1.4f),
                new Vector3(-5.8f, -0.05f, -2.8f),
                new Vector3(-5.8f, -0.05f, -4.1f),
                new Vector3(-0.6f, 0.12f, -3.5f),

                // Right swept main wing (4..7)
                new Vector3(0.55f, 0.12f, 1.4f),
                new Vector3(0.6f, 0.12f, -3.5f),
                new Vector3(5.8f, -0.05f, -4.1f),
                new Vector3(5.8f, -0.05f, -2.8f),

                // Left tailplane (8..11)
                new Vector3(-0.5f, 0.15f, -3.9f),
                new Vector3(-2.6f, 0.1f, -5.0f),
                new Vector3(-2.6f, 0.1f, -5.7f),
                new Vector3(-0.5f, 0.15f, -5.4f),

                // Right tailplane (12..15)
                new Vector3(0.5f, 0.15f, -3.9f),
                new Vector3(0.5f, 0.15f, -5.4f),
                new Vector3(2.6f, 0.1f, -5.7f),
                new Vector3(2.6f, 0.1f, -5.0f)
            };

            int[] tris =
            {
                // Double-sided clean quads
                0, 3, 2, 0, 2, 1,  0, 1, 2, 0, 2, 3,
                4, 5, 6, 4, 6, 7,  4, 7, 6, 4, 6, 5,
                8, 11, 10, 8, 10, 9,  8, 9, 10, 8, 10, 11,
                12, 13, 14, 12, 14, 15,  12, 15, 14, 12, 14, 13
            };

            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static int CountMeshTriangles(GameObject root)
        {
            int total = 0;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf && mf.sharedMesh)
                    total += mf.sharedMesh.triangles.Length / 3;
            }
            return total;
        }

        private static Transform FindChildRecursive(Transform root, string exactName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, exactName, StringComparison.Ordinal))
                    return t;
            }
            return null;
        }

        private static void WireRotors(AirTarget target, AirTarget.RotorSpinEntry[] entries)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty("spinningRotors");
            prop.ClearArray();
            for (int i = 0; i < entries.Length; i++)
            {
                prop.InsertArrayElementAtIndex(i);
                SerializedProperty elem = prop.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("rotor").objectReferenceValue = entries[i].rotor;
                elem.FindPropertyRelative("localAxis").vector3Value = entries[i].localAxis;
                elem.FindPropertyRelative("degreesPerSecond").floatValue = entries[i].degreesPerSecond;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateOrUpdateLevelConfig(
            string assetPath,
            string levelId,
            string title,
            string sceneName,
            string nextSceneName,
            LevelCameraPolicy policy,
            CameraViewMode startMode,
            WeaponData[] weapons,
            int startingMines,
            string objectiveSummary,
            int targetCountOverride,
            float failDelaySeconds)
        {
            LevelConfig cfg = AssetDatabase.LoadAssetAtPath<LevelConfig>(assetPath);
            if (!cfg)
            {
                cfg = ScriptableObject.CreateInstance<LevelConfig>();
                AssetDatabase.CreateAsset(cfg, assetPath);
            }

            cfg.levelId = levelId;
            cfg.displayTitle = title;
            cfg.sceneName = sceneName;
            cfg.nextSceneName = nextSceneName;
            cfg.cameraPolicy = policy;
            cfg.startingCameraMode = startMode;
            cfg.startingWeapons = weapons;
            cfg.startingMines = startingMines;
            cfg.objectiveSummary = objectiveSummary;
            cfg.targetCountOverride = targetCountOverride;
            cfg.failDelaySeconds = failDelaySeconds;
            EditorUtility.SetDirty(cfg);
        }

        private static void SetupEnvironmentLighting(Color ambient)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;

            GameObject lightGo = new GameObject("Directional Light");
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.2f;
            l.color = new Color(1f, 0.96f, 0.88f, 1f);
            l.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (mat)
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void InstantiateProp(string prefabPath, Transform parent, Vector3 pos, Quaternion rot)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (!p)
                return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(p, parent);
            inst.transform.SetPositionAndRotation(pos, rot);
        }

        private static Material CreateOrUpdateUrpMat(string path, Color color, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (!mat)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Bounds CalculateBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.one);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static void WireField(UnityEngine.Object target, string fieldName, object value)
        {
            if (!target) return;
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop == null)
                return;

            switch (value)
            {
                case UnityEngine.Object objRef:
                    prop.objectReferenceValue = objRef;
                    break;
                case float f:
                    prop.floatValue = f;
                    break;
                case int i:
                    prop.intValue = i;
                    break;
                case bool b:
                    prop.boolValue = b;
                    break;
                case string s:
                    prop.stringValue = s;
                    break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreateUiRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static TouchButton CreateTouchButton(
            string name,
            Transform parent,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            string label,
            Color color,
            bool passDragLook)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = true;

            TouchButton btn = go.AddComponent<TouchButton>();
            WireField(btn, "passDragToLook", passDragLook);

            TMP_Text txt = CreateHudText("Label", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(8f, 8f), label, 22f, TextAlignmentOptions.Center, Color.white);
            txt.raycastTarget = false;
            return btn;
        }

        private static Button CreateMenuButton(string name, Transform parent, Vector2 anchoredPos, Vector2 size, string label, Color color)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = color;
            Button btn = go.AddComponent<Button>();

            TMP_Text txt = CreateHudText("Label", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size, label, 24f, TextAlignmentOptions.Center, Color.white);
            txt.raycastTarget = false;
            return btn;
        }

        private static void CreateCrosshairTick(string name, Transform parent, Vector2 anchor, Vector2 size, Color color)
        {
            GameObject tick = CreateUiRect(name, parent);
            RectTransform rt = tick.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            Image img = tick.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static TMP_Text CreateHudText(
            string name,
            Transform parent,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            string text,
            float fontSize,
            TextAlignmentOptions align,
            Color color)
        {
            GameObject go = CreateUiRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void WriteMonoWav(string assetPath, float[] samples, int sampleRate)
        {
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));

            using FileStream fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write);
            using BinaryWriter bw = new BinaryWriter(fs);

            int byteRate = sampleRate * 2;
            int subchunk2Size = samples.Length * 2;

            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + subchunk2Size);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)1);
            bw.Write(sampleRate);
            bw.Write(byteRate);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(subchunk2Size);

            for (int i = 0; i < samples.Length; i++)
            {
                short pcm = (short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue);
                bw.Write(pcm);
            }
        }
    }
}
