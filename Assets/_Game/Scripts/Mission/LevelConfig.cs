using MobileTacticalFPS.Player;
using MobileTacticalFPS.Weapons;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    [CreateAssetMenu(fileName = "LevelConfig", menuName = "MobileTacticalFPS/Level Config")]
    public class LevelConfig : ScriptableObject
    {
        [Header("Identity")]
        public string levelId = "level_01";
        public string displayTitle = "Bölüm 1: Mayın Pusu";
        public string sceneName = "Level01_MineAmbush";
        public string nextSceneName = "Level02_RpgConvoy";

        [Header("Camera & Loadout")]
        public LevelCameraPolicy cameraPolicy = LevelCameraPolicy.Toggleable;
        public CameraViewMode startingCameraMode = CameraViewMode.FirstPerson;
        public WeaponData[] startingWeapons;
        [Min(0)] public int startingMines = 3;

        [Header("Objective")]
        [TextArea(1, 3)]
        public string objectiveSummary = "Konvoydaki tüm araçları imha et.";
        [Tooltip("0 = sahnedeki tüm IMissionTarget hedeflerini otomatik say.")]
        [Min(0)] public int targetCountOverride = 0;
        [Min(0f)] public float failDelaySeconds = 2.75f;
    }
}
