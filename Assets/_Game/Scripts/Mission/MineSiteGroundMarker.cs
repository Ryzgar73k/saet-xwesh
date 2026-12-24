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
        [SerializeField] private GameObject labelObject;

        private MinePlantingController _mines;
        private MissionSequenceController _sequence;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _properties;
        private int _lastState = -1;

        public void Configure(Transform target, int number, GameObject label = null)
        {
            site = target;
            siteNumber = number;
            labelObject = label;
        }

        private void Awake()
        {
            _mines = FindAnyObjectByType<MinePlantingController>();
            _sequence = FindAnyObjectByType<MissionSequenceController>();
            _renderer = GetComponent<MeshRenderer>();
            _properties = new MaterialPropertyBlock();
            if (!labelObject)
            {
                Transform child = transform.Find("SiteNumber");
                if (child) labelObject = child.gameObject;
            }
            if (labelObject)
            {
                TMPro.TextMeshPro tmp = labelObject.GetComponent<TMPro.TextMeshPro>();
                if (tmp)
                {
                    tmp.outlineWidth = 0.28f;
                    tmp.outlineColor = new Color(0f, 0f, 0f, 0.95f);
                }
            }
        }

        private void Update()
        {
            if (!site || !_mines) return;
            float siteRadius = 4f;
            bool inPlantPhase = _sequence && _sequence.IsRunning &&
                _sequence.CurrentPhase.kind == MissionPhaseKind.PlantMines;
            if (inPlantPhase && _sequence.CurrentPhase.mineSiteRadius > 0.5f)
                siteRadius = _sequence.CurrentPhase.mineSiteRadius;
            bool pastPlantPhase = _sequence && _sequence.IsRunning &&
                (_sequence.PhaseIndex > 3 ||
                 (_sequence.CurrentPhase.kind != MissionPhaseKind.PlantMines &&
                  _sequence.CurrentPhase.kind != MissionPhaseKind.ReachPoint &&
                  _sequence.CurrentPhase.kind != MissionPhaseKind.Observe));
            bool spent = pastPlantPhase && _mines.PlantedMineCount == 0;
            if (labelObject) labelObject.SetActive(!spent);
            bool filled = _mines.IsSiteFilled(site, siteRadius);
            int state = spent ? 3 : filled ? 2 :
                _mines.PlantedMineCount + 1 == siteNumber ? 1 : 0;

            if (state == 3)
            {
                if (_renderer.enabled) _renderer.enabled = false;
                _lastState = state;
                return;
            }
            if (!_renderer.enabled) _renderer.enabled = true;

            if (state == 1)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.2f);
                float alpha = Mathf.Lerp(0.72f, 0.98f, pulse);
                float hdr = Mathf.Lerp(0.92f, 1.35f, pulse);
                Color activeColor = new Color(1f * hdr, 0.72f * hdr, 0.15f * hdr, alpha);
                _renderer.GetPropertyBlock(_properties);
                _properties.SetColor("_BaseColor", activeColor);
                _properties.SetColor("_Color", activeColor);
                _renderer.SetPropertyBlock(_properties);
                _lastState = state;
                return;
            }

            if (state == _lastState) return;
            _lastState = state;
            Color color = state == 2
                ? new Color(0.22f, 0.95f, 0.52f, 0.88f)
                : new Color(0.50f, 0.56f, 0.62f, 0.52f);
            _renderer.GetPropertyBlock(_properties);
            _properties.SetColor("_BaseColor", color);
            _properties.SetColor("_Color", color);
            _renderer.SetPropertyBlock(_properties);
        }
    }
}
