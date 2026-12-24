# MobileTacticalFPS — Bölüm Görsel & Test Durumu (Option A Stilize Low-Poly)

Tüm bölümler `Level01_MineAmbush` (altın şablon, `main` commit `4cd317b`) kalite çıtasına yükseltilirken her bölüm kendi atmosferi, saati ve görev kimliğini korur.

| Bölüm | Sahne | Atmosfer / Saat | PC + Mobile GPU | PlayMode Testi | Durum |
|---|---|---|---|---|---|
| 1 | `Level01_MineAmbush.unity` | Puslu Çöl Şafağı | Doğrulandı | 41/41 (Regresyon: Aşama 0) | Altın Şablon (Dokunulmadı) |
| 2 | `Level02_RpgConvoy.unity` | Altın Sabah Kanyonu | 6/6 PNG Temiz | 2/2 Geçti (`Level02_`) | Tamamlandı |
| 3 | `Level03_DroneDefense.unity` | Öğle Çöl Karakolu | Bekliyor | Bekliyor | Çalışılıyor |
| 4 | `Level04_HelicopterDown.unity` | Öğleden Sonra Kızıl Kanyon | Bekliyor | Bekliyor | Bekliyor |
| 5 | `Level05_BixiAntiAir.unity` | İkindi Hava Üssü | Bekliyor | Bekliyor | Bekliyor |
| 6 | `Level06_ConvoyInfantry.unity` | Gün Batımı Vadisi | Bekliyor | Bekliyor | Bekliyor |
| 7 | `Level07_CombinedArms.unity` | Alacakaranlık Kanyonu | Bekliyor | Bekliyor | Bekliyor |
| 8 | `Level08_HangarRaid.unity` | Ay Işıklı Gece Çöl Üssü | Bekliyor | Bekliyor | Bekliyor |

## Öne Çıkan Ortak İyileştirmeler
- **Aşama 0 (`a0583f7`):** Paylaşımlı `StylizedLevelKit.cs`, `RocketProjectile` şok dalgası + 3D krater, `AirTarget` metal kıvılcım/hitmarker/hasar dumanı/düşüş krateri, `EmplacementWeapon` namlu ışığı/FOV vuruşu/isabet kıvılcımı, `EnemyAssaultDirector` Türkçe gizlilik etiketleri, `Level01_EarlyAlarm` test stabilizasyonu.
- **Level 2:** `OverlookRidge_Slab` z-fighting ayrımı, eğimli sabah güneşi, 3 katmanlı ufuk dağları, 3D bulutlar, kesintisiz kalınlaştırılmış elektrik hatları, farlı konvoy araçları, gözetleme kulesi/projektör/nöbetçi. **Kritik bug fix:** `RocketProjectile.TryGetHullBounds` artık `Headlight_Beam_*` (24m), `Taillight_*`, `ParticleSystemRenderer`, `TrailRenderer` ve `LineRenderer` meshlerini araç gövdesine dahil etmiyor.
