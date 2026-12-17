using MobileTacticalFPS.Weapons;
using UnityEngine;

namespace MobileTacticalFPS.Mission
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class MineSiteGroundMarker : MonoBehaviour
    {
        [SerializeField] private Transform site;
        [SerializeField] private int siteNumber;

        private MinePlantingController _mines;
        private MissionSequenceController _sequence;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _properties;
        private int _lastState = -1;

        public void Configure(Transform target, int number)
        {
            site = target;
            siteNumber = number;
        }

        private void Awake()
        {
            _mines = FindAnyObjectByType<MinePlantingController>();
            _sequence = FindAnyObjectByType<MissionSequenceController>();
            _renderer = GetComponent<MeshRenderer>();
            _properties = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (!site || !_mines) return;
            bool spent = _sequence && _sequence.IsRunning &&
                _sequence.CurrentPhase.kind == MissionPhaseKind.DefeatTargets &&
                _mines.PlantedMineCount == 0;
            int state = spent ? 3 : _mines.IsSiteFilled(site, 2f) ? 2 :
                _mines.PlantedMineCount + 1 == siteNumber ? 1 : 0;
            if (state == _lastState) return;
            _lastState = state;
            Color color = state == 3 ? new Color(0.22f, 0.25f, 0.26f) :
                state == 2 ? new Color(0.22f, 0.82f, 0.48f) :
                state == 1 ? new Color(1f, 0.75f, 0.14f) : new Color(0.42f, 0.45f, 0.48f);
            _renderer.GetPropertyBlock(_properties);
            _properties.SetColor("_BaseColor", color);
            _properties.SetColor("_Color", color);
            _renderer.SetPropertyBlock(_properties);
        }
    }
}
