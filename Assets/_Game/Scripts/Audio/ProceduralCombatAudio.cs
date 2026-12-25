using UnityEngine;

namespace MobileTacticalFPS.Audio
{
    /// <summary>
    /// Lightweight runtime procedural SFX synthesizer for tactile FPS feedback
    /// (hitmarkers, footsteps, landings, reload clicks, detonator click, ricochets, diesel engine).
    /// Clips are synthesized once at 22.05 kHz mono and cached; cleared on SubsystemRegistration.
    /// </summary>
    public static class ProceduralCombatAudio
    {
        private const int SampleRate = 22050;

        private static AudioClip s_hitBody;
        private static AudioClip s_hitHead;
        private static AudioClip s_hitKill;
        private static AudioClip s_stepSand;
        private static AudioClip s_stepAsphalt;
        private static AudioClip s_landing;
        private static AudioClip s_reloadOut;
        private static AudioClip s_reloadIn;
        private static AudioClip s_reloadBolt;
        private static AudioClip s_detonatorClick;
        private static AudioClip s_ricochet;
        private static AudioClip s_dieselEngine;
        private static AudioClip s_stealthTick;
        private static AudioClip s_alarmStinger;
        private static AudioClip s_dryFire;
        private static AudioClip s_weaponSwitch;
        private static AudioClip s_crouchRustle;
        private static AudioClip s_shellPing;
        private static AudioClip s_heartbeat;
        private static AudioClip s_reconPing;
        private static AudioClip s_radioSquelch;
        private static AudioClip s_missionSuccess;
        private static AudioClip s_missionFail;
        private static AudioClip s_airTelegraph;
        private static AudioClip s_phaseBanner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            DestroyClip(ref s_hitBody);
            DestroyClip(ref s_hitHead);
            DestroyClip(ref s_hitKill);
            DestroyClip(ref s_stepSand);
            DestroyClip(ref s_stepAsphalt);
            DestroyClip(ref s_landing);
            DestroyClip(ref s_reloadOut);
            DestroyClip(ref s_reloadIn);
            DestroyClip(ref s_reloadBolt);
            DestroyClip(ref s_detonatorClick);
            DestroyClip(ref s_ricochet);
            DestroyClip(ref s_dieselEngine);
            DestroyClip(ref s_stealthTick);
            DestroyClip(ref s_alarmStinger);
            DestroyClip(ref s_dryFire);
            DestroyClip(ref s_weaponSwitch);
            DestroyClip(ref s_crouchRustle);
            DestroyClip(ref s_shellPing);
            DestroyClip(ref s_heartbeat);
            DestroyClip(ref s_reconPing);
            DestroyClip(ref s_radioSquelch);
            DestroyClip(ref s_missionSuccess);
            DestroyClip(ref s_missionFail);
            DestroyClip(ref s_airTelegraph);
            DestroyClip(ref s_phaseBanner);
        }

        private static void DestroyClip(ref AudioClip clip)
        {
            if (clip)
            {
                if (Application.isPlaying)
                    Object.Destroy(clip);
                else
                    Object.DestroyImmediate(clip);
                clip = null;
            }
        }

        // ── Public playback helpers ─────────────────────────────────────────────

        public static void PlayHitmarker(bool isHeadshot, bool isKill)
        {
            if (!AudioManager.Instance) return;
            AudioClip clip = isHeadshot ? GetHeadshotHitClip() : (isKill ? GetKillConfirmClip() : GetBodyHitClip());
            AudioManager.Instance.PlayUi(clip, isHeadshot ? 0.58f : (isKill ? 0.55f : 0.42f));
        }

        public static void PlayFootstep(Vector3 pos, bool onAsphalt, bool sprinting, bool crouching)
        {
            if (!AudioManager.Instance) return;
            AudioClip clip = onAsphalt ? GetFootstepAsphaltClip() : GetFootstepSandClip();
            float vol = crouching ? 0.14f : (sprinting ? 0.40f : 0.25f);
            AudioManager.Instance.PlayAt(clip, pos, vol, 0.09f, 0.35f);
        }

        public static void PlayLanding(Vector3 pos, float fallFactor)
        {
            if (!AudioManager.Instance) return;
            float vol = Mathf.Lerp(0.28f, 0.62f, Mathf.Clamp01(fallFactor));
            AudioManager.Instance.PlayAt(GetLandingClip(), pos, vol, 0.06f, 0.35f);
        }

        public static void PlayReloadClick(int stage)
        {
            if (!AudioManager.Instance) return;
            AudioClip clip = GetReloadClickClip(stage);
            AudioManager.Instance.PlayUi(clip, stage == 2 ? 0.48f : 0.38f);
        }

        public static void PlayDetonatorClick()
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayUi(GetDetonatorClickClip(), 0.55f);
        }

        public static void PlayMetalRicochet(Vector3 pos)
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayAt(GetMetalRicochetClip(), pos, 0.48f, 0.12f, 0.78f);
        }

        public static void PlayStealthTick(float detection01)
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayUi(GetStealthTickClip(), Mathf.Lerp(0.16f, 0.38f, Mathf.Clamp01(detection01)));
        }

        public static void PlayAlarmStinger()
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayUi(GetAlarmStingerClip(), 0.55f);
        }

        public static void PlayDryFireClick()
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayUi(GetDryFireClickClip(), 0.42f);
        }

        public static void PlayWeaponSwitch()
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayUi(GetWeaponSwitchClip(), 0.34f);
        }

        public static void PlayCrouchRustle(Vector3 pos, bool down)
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayAt(GetCrouchRustleClip(), pos, down ? 0.22f : 0.18f, 0.08f, 0.15f);
        }

        public static void PlayShellPing(Vector3 pos)
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayAt(GetShellPingClip(), pos, 0.18f, 0.14f, 0.55f);
        }

        public static void PlayHeartbeat()
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayUi(GetHeartbeatClip(), 0.38f);
        }

        public static void PlayReconPing()
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayUi(GetReconPingClip(), 0.32f);
        }

        public static void PlayRadioSquelch()
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayUi(GetRadioSquelchClip(), 0.28f);
        }

        public static void PlayMissionOutcome(bool won)
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayUi(won ? GetMissionSuccessClip() : GetMissionFailClip(), 0.52f);
        }

        public static void PlayAirTelegraphTone()
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayUi(GetAirTelegraphClip(), 0.44f);
        }

        public static void PlayPhaseBannerChime()
        {
            if (!AudioManager.Instance) return;
            AudioManager.Instance.PlayUi(GetPhaseBannerClip(), 0.30f);
        }

        // ── Public cached clip getters ──────────────────────────────────────────

        public static AudioClip GetBodyHitClip()
        {
            if (s_hitBody) return s_hitBody;
            int n = (int)(SampleRate * 0.065f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 68f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * 1900f * t) * 0.65f + HashNoise(i) * 0.35f) * env * 0.8f;
            }
            s_hitBody = MakeClip("Proc_HitBody", data, false);
            return s_hitBody;
        }

        public static AudioClip GetHeadshotHitClip()
        {
            if (s_hitHead) return s_hitHead;
            int n = (int)(SampleRate * 0.16f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 24f);
                float ping = Mathf.Sin(2f * Mathf.PI * 2650f * t) * 0.55f
                           + Mathf.Sin(2f * Mathf.PI * 3950f * t) * 0.30f;
                float click = HashNoise(i) * Mathf.Exp(-t * 95f) * 0.35f;
                data[i] = Mathf.Clamp((ping * env + click) * 0.85f, -1f, 1f);
            }
            s_hitHead = MakeClip("Proc_HitHead", data, false);
            return s_hitHead;
        }

        public static AudioClip GetKillConfirmClip()
        {
            if (s_hitKill) return s_hitKill;
            int n = (int)(SampleRate * 0.14f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float tick = Mathf.Sin(2f * Mathf.PI * 2100f * t) * Mathf.Exp(-t * 58f) * 0.55f;
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 75f, t / 0.14f) * t) * Mathf.Exp(-t * 22f) * 0.6f;
                data[i] = Mathf.Clamp(tick + thump, -1f, 1f);
            }
            s_hitKill = MakeClip("Proc_HitKill", data, false);
            return s_hitKill;
        }

        public static AudioClip GetFootstepSandClip()
        {
            if (s_stepSand) return s_stepSand;
            int n = (int)(SampleRate * 0.12f);
            float[] data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.02f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 24f);
                lp = Mathf.Lerp(lp, HashNoise(i + 17), 0.24f);
                float grit = HashNoise(i + 91) * 0.18f;
                data[i] = Mathf.Clamp((lp * 0.9f + grit) * env * 0.95f, -1f, 1f);
            }
            s_stepSand = MakeClip("Proc_StepSand", data, false);
            return s_stepSand;
        }

        public static AudioClip GetFootstepAsphaltClip()
        {
            if (s_stepAsphalt) return s_stepAsphalt;
            int n = (int)(SampleRate * 0.095f);
            float[] data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 42f);
                lp = Mathf.Lerp(lp, HashNoise(i + 53), 0.35f);
                float boot = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(175f, 65f, t / 0.095f) * t) * 0.55f;
                data[i] = Mathf.Clamp((boot + lp * 0.45f) * env * 0.9f, -1f, 1f);
            }
            s_stepAsphalt = MakeClip("Proc_StepAsphalt", data, false);
            return s_stepAsphalt;
        }

        public static AudioClip GetLandingClip()
        {
            if (s_landing) return s_landing;
            int n = (int)(SampleRate * 0.18f);
            float[] data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 19f);
                lp = Mathf.Lerp(lp, HashNoise(i + 131), 0.18f);
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(130f, 42f, t / 0.18f) * t) * 0.72f;
                data[i] = Mathf.Clamp((thud + lp * 0.55f) * env, -1f, 1f);
            }
            s_landing = MakeClip("Proc_Landing", data, false);
            return s_landing;
        }

        public static AudioClip GetReloadClickClip(int stage)
        {
            if (stage <= 0)
            {
                if (s_reloadOut) return s_reloadOut;
                s_reloadOut = BuildClickClip("Proc_ReloadOut", 920f, 0.075f, 0.55f);
                return s_reloadOut;
            }
            if (stage == 1)
            {
                if (s_reloadIn) return s_reloadIn;
                s_reloadIn = BuildClickClip("Proc_ReloadIn", 1280f, 0.085f, 0.75f);
                return s_reloadIn;
            }
            if (s_reloadBolt) return s_reloadBolt;
            int n = (int)(SampleRate * 0.14f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float e1 = Mathf.Exp(-t * 55f);
                float t2 = Mathf.Max(0f, t - 0.055f);
                float e2 = t >= 0.055f ? Mathf.Exp(-t2 * 45f) : 0f;
                float c1 = (Mathf.Sin(2f * Mathf.PI * 1100f * t) * 0.4f + HashNoise(i) * 0.6f) * e1;
                float c2 = (Mathf.Sin(2f * Mathf.PI * 1750f * t2) * 0.5f + HashNoise(i + 7) * 0.5f) * e2;
                data[i] = Mathf.Clamp((c1 * 0.7f + c2 * 0.9f) * 0.85f, -1f, 1f);
            }
            s_reloadBolt = MakeClip("Proc_ReloadBolt", data, false);
            return s_reloadBolt;
        }

        public static AudioClip GetDetonatorClickClip()
        {
            if (s_detonatorClick) return s_detonatorClick;
            s_detonatorClick = BuildClickClip("Proc_DetonatorClick", 2400f, 0.07f, 0.85f);
            return s_detonatorClick;
        }

        public static AudioClip GetMetalRicochetClip()
        {
            if (s_ricochet) return s_ricochet;
            int n = (int)(SampleRate * 0.19f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 17f);
                float freq = Mathf.Lerp(2900f, 1100f, t / 0.19f);
                float ping = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f;
                float crack = HashNoise(i + 29) * Mathf.Exp(-t * 80f) * 0.55f;
                data[i] = Mathf.Clamp((ping * env + crack) * 0.82f, -1f, 1f);
            }
            s_ricochet = MakeClip("Proc_Ricochet", data, false);
            return s_ricochet;
        }

        public static AudioClip GetDieselEngineLoopClip()
        {
            if (s_dieselEngine) return s_dieselEngine;
            const float duration = 1.6f;
            int n = (int)(SampleRate * duration);
            float[] data = new float[n];
            float lp = 0f;
            // Integer cycle counts per 1.6s ensure a seamless loop seam!
            float baseHz = 30f; // 48 cycles per 1.6s
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float chug = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 10f * t);
                float hum = Mathf.Sin(2f * Mathf.PI * baseHz * t) * 0.45f
                          + Mathf.Sin(2f * Mathf.PI * (baseHz * 2f) * t) * 0.26f
                          + Mathf.Sin(2f * Mathf.PI * (baseHz * 3f) * t) * 0.14f;
                lp = Mathf.Lerp(lp, HashNoise(i + 307), 0.12f);
                data[i] = Mathf.Clamp((hum * chug + lp * 0.18f) * 0.65f, -1f, 1f);
            }
            s_dieselEngine = MakeClip("Proc_DieselLoop", data, false);
            return s_dieselEngine;
        }

        public static AudioClip GetStealthTickClip()
        {
            if (s_stealthTick) return s_stealthTick;
            int n = (int)(SampleRate * 0.085f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.008f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 36f);
                float freq = Mathf.Lerp(420f, 560f, t / 0.085f);
                data[i] = Mathf.Clamp(Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.75f, -1f, 1f);
            }
            s_stealthTick = MakeClip("Proc_StealthTick", data, false);
            return s_stealthTick;
        }

        public static AudioClip GetAlarmStingerClip()
        {
            if (s_alarmStinger) return s_alarmStinger;
            int n = (int)(SampleRate * 0.34f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float pulse1 = t < 0.14f ? Mathf.Exp(-t * 14f) * Mathf.Sin(2f * Mathf.PI * 820f * t) : 0f;
                float t2 = t - 0.16f;
                float pulse2 = t2 >= 0f ? Mathf.Exp(-t2 * 12f) * Mathf.Sin(2f * Mathf.PI * 640f * t2) : 0f;
                data[i] = Mathf.Clamp((pulse1 + pulse2) * 0.7f, -1f, 1f);
            }
            s_alarmStinger = MakeClip("Proc_AlarmStinger", data, false);
            return s_alarmStinger;
        }

        public static AudioClip GetDryFireClickClip()
        {
            if (s_dryFire) return s_dryFire;
            s_dryFire = BuildClickClip("Proc_DryFire", 1650f, 0.055f, 0.72f);
            return s_dryFire;
        }

        public static AudioClip GetWeaponSwitchClip()
        {
            if (s_weaponSwitch) return s_weaponSwitch;
            int n = (int)(SampleRate * 0.13f);
            float[] data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                lp = Mathf.Lerp(lp, HashNoise(i + 211), 0.18f);
                float brush = lp * Mathf.Sin(Mathf.Clamp01(t / 0.11f) * Mathf.PI) * 0.45f;
                float tLatch = Mathf.Max(0f, t - 0.065f);
                float latch = t >= 0.065f
                    ? (Mathf.Sin(2f * Mathf.PI * 1450f * tLatch) * 0.5f + HashNoise(i + 19) * 0.5f) * Mathf.Exp(-tLatch * 68f) * 0.75f
                    : 0f;
                data[i] = Mathf.Clamp(brush + latch, -1f, 1f);
            }
            s_weaponSwitch = MakeClip("Proc_WeaponSwitch", data, false);
            return s_weaponSwitch;
        }

        public static AudioClip GetCrouchRustleClip()
        {
            if (s_crouchRustle) return s_crouchRustle;
            int n = (int)(SampleRate * 0.11f);
            float[] data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.11f) * Mathf.PI);
                lp = Mathf.Lerp(lp, HashNoise(i + 389), 0.14f);
                data[i] = Mathf.Clamp(lp * env * 0.85f, -1f, 1f);
            }
            s_crouchRustle = MakeClip("Proc_CrouchRustle", data, false);
            return s_crouchRustle;
        }

        public static AudioClip GetShellPingClip()
        {
            if (s_shellPing) return s_shellPing;
            int n = (int)(SampleRate * 0.09f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 48f);
                float ring = Mathf.Sin(2f * Mathf.PI * 4800f * t) * 0.5f
                           + Mathf.Sin(2f * Mathf.PI * 6100f * t) * 0.35f;
                data[i] = Mathf.Clamp(ring * env * 0.75f, -1f, 1f);
            }
            s_shellPing = MakeClip("Proc_ShellPing", data, false);
            return s_shellPing;
        }

        public static AudioClip GetHeartbeatClip()
        {
            if (s_heartbeat) return s_heartbeat;
            int n = (int)(SampleRate * 0.36f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float lub = t < 0.14f ? Mathf.Sin(2f * Mathf.PI * 56f * t) * Mathf.Exp(-t * 22f) * 0.9f : 0f;
                float td = t - 0.17f;
                float dub = td >= 0f ? Mathf.Sin(2f * Mathf.PI * 44f * td) * Mathf.Exp(-td * 24f) * 0.72f : 0f;
                data[i] = Mathf.Clamp(lub + dub, -1f, 1f);
            }
            s_heartbeat = MakeClip("Proc_Heartbeat", data, false);
            return s_heartbeat;
        }

        public static AudioClip GetReconPingClip()
        {
            if (s_reconPing) return s_reconPing;
            int n = (int)(SampleRate * 0.14f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.01f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 20f);
                float freq = Mathf.Lerp(1480f, 2200f, t / 0.14f);
                data[i] = Mathf.Clamp(Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.65f, -1f, 1f);
            }
            s_reconPing = MakeClip("Proc_ReconPing", data, false);
            return s_reconPing;
        }

        public static AudioClip GetRadioSquelchClip()
        {
            if (s_radioSquelch) return s_radioSquelch;
            int n = (int)(SampleRate * 0.09f);
            float[] data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.012f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 32f);
                lp = Mathf.Lerp(lp, HashNoise(i + 503), 0.35f);
                float tone = Mathf.Sin(2f * Mathf.PI * 1920f * t) * 0.25f;
                data[i] = Mathf.Clamp((lp * 0.72f + tone) * env * 0.85f, -1f, 1f);
            }
            s_radioSquelch = MakeClip("Proc_RadioSquelch", data, false);
            return s_radioSquelch;
        }

        public static AudioClip GetMissionSuccessClip()
        {
            if (s_missionSuccess) return s_missionSuccess;
            int n = (int)(SampleRate * 0.42f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float n1 = t < 0.22f ? Mathf.Sin(2f * Mathf.PI * 523.25f * t) * Mathf.Exp(-t * 10f) * 0.55f : 0f;
                float t2 = t - 0.14f;
                float n2 = t2 >= 0f ? Mathf.Sin(2f * Mathf.PI * 783.99f * t2) * Mathf.Exp(-t2 * 7.5f) * 0.65f : 0f;
                data[i] = Mathf.Clamp(n1 + n2, -1f, 1f);
            }
            s_missionSuccess = MakeClip("Proc_MissionSuccess", data, false);
            return s_missionSuccess;
        }

        public static AudioClip GetMissionFailClip()
        {
            if (s_missionFail) return s_missionFail;
            int n = (int)(SampleRate * 0.48f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float n1 = t < 0.26f ? Mathf.Sin(2f * Mathf.PI * 220f * t) * Mathf.Exp(-t * 8f) * 0.6f : 0f;
                float t2 = t - 0.18f;
                float n2 = t2 >= 0f ? Mathf.Sin(2f * Mathf.PI * 146.83f * t2) * Mathf.Exp(-t2 * 6.5f) * 0.68f : 0f;
                data[i] = Mathf.Clamp(n1 + n2, -1f, 1f);
            }
            s_missionFail = MakeClip("Proc_MissionFail", data, false);
            return s_missionFail;
        }

        public static AudioClip GetAirTelegraphClip()
        {
            if (s_airTelegraph) return s_airTelegraph;
            int n = (int)(SampleRate * 0.30f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float p1 = t < 0.11f ? Mathf.Sin(2f * Mathf.PI * 1380f * t) * Mathf.Exp(-t * 18f) * 0.68f : 0f;
                float t2 = t - 0.14f;
                float p2 = t2 >= 0f ? Mathf.Sin(2f * Mathf.PI * 1840f * t2) * Mathf.Exp(-t2 * 16f) * 0.78f : 0f;
                data[i] = Mathf.Clamp(p1 + p2, -1f, 1f);
            }
            s_airTelegraph = MakeClip("Proc_AirTelegraph", data, false);
            return s_airTelegraph;
        }

        public static AudioClip GetPhaseBannerClip()
        {
            if (s_phaseBanner) return s_phaseBanner;
            int n = (int)(SampleRate * 0.22f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float p1 = Mathf.Sin(2f * Mathf.PI * 660f * t) * Mathf.Exp(-t * 16f) * 0.42f;
                float t2 = t - 0.06f;
                float p2 = t2 >= 0f ? Mathf.Sin(2f * Mathf.PI * 990f * t2) * Mathf.Exp(-t2 * 14f) * 0.45f : 0f;
                data[i] = Mathf.Clamp(p1 + p2, -1f, 1f);
            }
            s_phaseBanner = MakeClip("Proc_PhaseBanner", data, false);
            return s_phaseBanner;
        }

        // ── Helpers ─────────────────────────────────────────────────────────────

        private static AudioClip BuildClickClip(string name, float freq, float duration, float strength)
        {
            int n = (int)(SampleRate * duration);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 62f);
                data[i] = Mathf.Clamp((Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f + HashNoise(i + 11) * 0.5f) * env * strength, -1f, 1f);
            }
            return MakeClip(name, data, false);
        }

        private static AudioClip MakeClip(string name, float[] samples, bool stream)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, stream);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float HashNoise(int index)
        {
            unchecked
            {
                int x = (index * 374761393) ^ 0x5bd1e995;
                x = (x ^ (x >> 13)) * 1274126177;
                x = x ^ (x >> 16);
                return ((x & 0xFFFF) / 32767.5f) - 1f;
            }
        }
    }
}
