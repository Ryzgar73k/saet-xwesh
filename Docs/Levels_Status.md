# MobileTacticalFPS — Bölüm Görsel & Derin Oynanış Durumu (Levels 1–8)

Tüm bölümler `Level01_MineAmbush` (altın şablon, `main` commit `4cd317b`) kalite çıtasına yükseltilirken her bölüm kendi atmosferi, saati ve görev kimliğini korur.

**Derin Oynanış / AI / Telsiz Cila Dalı:** `feat/levels-2-8-deep-polish` (`main` `e236332` üstünden, merge/push yapılmadı)
**Level 1 V2 Yeni Altın Şablon Pilot Dalı:** `feat/level01-v2-gold-template` (`feat/levels-2-8-deep-polish` `03d7bf2` üstünden, merge/push yapılmadı)

| Bölüm | Sahne | Atmosfer / Saat | Faz & Telsiz Akışı | AI / Kule / Takviye | PC + Mobile GPU | PlayMode Testi | Commit | Durum |
|---|---|---|---|---|---|---|---|---|
| 1 V2 | `Level01_MineAmbush.unity` | Puslu Çöl Şafağı (3 Bölge + V2 Landmarklar) | Akıcı (kilit yok, serbest sıra mayın) + Orijinal Telsiz | 2 Kule Nöbetçisi + Takviye + Panik Konvoy | 12/12 PNG Temiz (6 açı × PC/Mobile) | `41/41` `Level01_` + `3/3` Kontrol (`44/44`) | `feat/level01-v2-gold-template` | Pilot Tamamlandı (İnceleme Bekliyor) |
| 1 | `Level01_MineAmbush.unity` | Puslu Çöl Şafağı | 7+ Faz + Orijinal Sesli Telsiz | 2 Kule Nöbetçisi + Takviye + Panik Konvoy | Doğrulandı | 38/38 + 2 (`Phase2PlayModeTests`: 40/40) | `4cd317b` | Önceki Altın Şablon |
| 2 | `Level02_RpgConvoy.unity` | Altın Sabah Kanyonu | `Observe` → Hummerlar → Ağır Tank (TTS) | `ConvoyAmbushDirector` (`1.55x` panik + geri ateş) + 1 Kule Nöbetçisi | 6/6 PNG Temiz | 2 eski + 4 yeni (`Level02DeepPlayModeTests`) | `fb7a602` | Tamamlandı |
| 3 | `Level03_DroneDefense.unity` | Öğle Çöl Karakolu | `Observe` → Ön Dalga (3) → Yüksek İrtifa (3) (TTS) | 6 Drone telgraf/hasar aşaması (duman/alev/crash) + siper LOS | 6/6 PNG Temiz | 1 eski + 4 yeni (`Level03DeepPlayModeTests`) | `c102eef` | Tamamlandı |
| 4 | `Level04_HelicopterDown.unity` | Öğleden Sonra Kızıl Kanyon | `Observe` → Saldırı Helikopteri (TTS) | Helikopter telgraf/bastırma + hasar aşamaları + 1 Vadi Kule Nöbetçisi | 6/6 PNG Temiz | 1 eski + 4 yeni (`Level04DeepPlayModeTests`) | `b913880` | Tamamlandı |
| 5 | `Level05_BixiAntiAir.unity` | İkindi Hava Üssü | `Observe` (Bixi kilitli) → Öncü Kol (3) → 2. Kol (2) (TTS) | 5 F-16 telgraf/bastırma + 2 Kule Nöbetçisi (`±56° yaw`) | 6/6 PNG Temiz | 1 eski + 4 yeni (`Level05DeepPlayModeTests`) | `6073d57` | Tamamlandı |
| 6 | `Level06_ConvoyInfantry.unity` | Gün Batımı Vadisi | `Observe` → Vadi Piyadesi (5) → Konvoy (2) (TTS) | `ConvoyAmbushDirector` (`1.65x`) + 2 Doğu Takviye + 1 Kule Nöbetçisi | 6/6 PNG Temiz | 2 eski + 4 yeni (`Level06DeepPlayModeTests`) | `80f86fa` | Tamamlandı |
| 7 | `Level07_CombinedArms.unity` | Alacakaranlık Kanyonu | `Observe` → Konvoy (3) → Piyade (5) → Helikopter (TTS) | `ConvoyAmbushDirector` (`1.70x`) + 2 Yan Takviye + Heli telgraf + 2 Kule Nöbetçisi | 6/6 PNG Temiz | 1 eski + 4 yeni (`Level07DeepPlayModeTests`) | `78382fc` | Tamamlandı |
| 8 | `Level08_HangarRaid.unity` | Ay Işıklı Gece Çöl Üssü | `Observe` → `ExternalStage 1/2/3` (`HangarCaptureZone`, TTS) | 3 aşamalı baskın + karşı saldırı dalgaları + 2 Gece Kule Nöbetçisi | 6/6 PNG Temiz | 1 eski + 4 yeni (`Level08DeepPlayModeTests`) | `9b8a957` | Tamamlandı |

## Final Tam Paket PlayMode Doğrulaması (`feat/levels-2-8-deep-polish`)
- **`Level02DeepPlayModeTests`:** `4/4` geçti (`0` fail)
- **`Level03DeepPlayModeTests`:** `4/4` geçti (`0` fail)
- **`Level04DeepPlayModeTests`:** `4/4` geçti (`0` fail)
- **`Level05DeepPlayModeTests`:** `4/4` geçti (`0` fail)
- **`Level06DeepPlayModeTests`:** `4/4` geçti (`0` fail)
- **`Level07DeepPlayModeTests`:** `4/4` geçti (`0` fail)
- **`Level08DeepPlayModeTests`:** `4/4` geçti (`0` fail)
- **`Phase2PlayModeTests`:** `40/40` geçti (`Level01_` 38 + `Level02_` 2)
- **`Phase3PlayModeTests`:** `3/3` geçti (`Level03_`, `Level04_`, `Level05_`)
- **`Phase4_1ControlsFixTests`:** `3/3` geçti
- **`Phase4PlayModeTests`:** `5/5` geçti (`Level06_`, `PlayerHealth_`, `Level07_`, `Level08_`, `MainMenu_`)
- **Toplam Doğrulanan Hedef Paket:** **`79/79` PlayMode testi geçti (`0` fail)** — önceki `51/51` + **`28` yeni derin davranış testi**.
- **Bilinen Kapsam Dışı Eski Test:** `Phase1SmokeTests.Phase1Sandbox_RuntimeSystems_WorkWithoutErrors` (`0/1`) — ModernHudOverhaul öncesi kaldırılan eski `CameraModeText` HUD öğesini arıyor (önceki `51/51` tabanında da yer almıyordu).
- **Korunan Dosyalar:** `ProjectSettings/GraphicsSettings.asset`, `Assets/_Game/Scenes/Level01_MineAmbush.unity`, `Assets/_Game/Fonts/SegoeUI SDF.asset` (geri alındı). Geçici `*Temp*` capture scriptleri ve `TestResults/` temizlendi.

## Aşama 0 — Ortak Çekirdek Derin Oynanış İyileştirmeleri (`b0ccd6a`)
- **25 Türkçe Windows TTS Placeholder Telsiz Klibi:** `Microsoft Tolga | tr-TR` (`Rate=2`) ile `Assets/_Game/Audio/Voice/level02_*.wav` … `level08_*.wav` üretildi (ElevenLabs ile birebir değiştirilebilir adlandırma) + `AudioHighPassFilter(350)` / `AudioLowPassFilter(3900)` telsiz filtresi + `RadioSquelch`.
- **`MissionSequenceController` & `MissionPresentationController`:** `autoAdvanceAfterFocus`, `IsObserveOrBriefingActive`, `AirTarget` recon etiketleme, `EmplacementWeapon.ActiveMounted` koruyucu kilit ve `PlayPhaseBannerChime()` faz geçiş sesi (Level 1 %100 geriye uyumlu).
- **`EmplacementWeapon`:** `IsFireExternallyLocked` / `SetExternalFireLock(bool)` + `Mount()` içinde `Observe` kilidi koruması.
- **`WatchtowerSentry`:** `_encounter == null` sahnelerde (L2, L4–L8) otonom projektör/görüş hattı angajmanı, `ConfigureCombat(...)`, `IsEngaging`, ölümde projektör kapatma ve `SetAlertLevel` (`IMissionTarget` DEĞİL, ana hedef sayıları korunur).
- **`ConvoyAmbushDirector` (Yeni):** L2/L6/L7 için ilk vuruş/imha sonrası panik hızlanması, geri bastırma ateşi (görünür izli mermi, siper raycast engeli), telsiz uyarısı ve `AlarmReinforcementController` tetiklemesi.
- **`AirTarget`:** 3 aşamalı hasar sistemi (`DamageStage`: `1` duman `<=65%`, `2` yoğun duman + titreyen alev `<=35%`, `3` crash `0%`), opt-in telgraflı hava saldırısı (`enableSplineOrLoopAirAttack`), `PlayAirTelegraphTone()` + Türkçe tehdit uyarısı ve hasar ile bastırma iptali (`WasAttackSuppressed`).
- **`EnemySoldierAI` & `AlarmReinforcementController`:** Açılış `Observe` fazında ateş/algı dondurma, özelleştirilebilir takviye duyuruları/balansı (`ConfigureDetails`, `ConfigureCombatBalance`).
- **`HangarCaptureZone`:** `IMissionStageSource` arayüzü (`stageId 1/2/3`) + aşama geçiş telsiz klipleri (`ConfigureRaidRadio`).
- **`MissionFlowKit` (Yeni Editor Helper):** L2–L8 için paylaşımlı HUD anchor, telsiz filtresi ve odak noktası kurulumu.
- **`MissionManager` Bug Fix (`6073d57`):** `_permanentlyDefeated` takibi ile `Destroy(gameObject, 7f)` sonrası sahneden silinen imha edilmiş hava hedeflerinin `DefeatedTargets` sayısından düşmesi engellendi (Level 5'te 5 yerine 3 sayma hatası kökten çözüldü).
