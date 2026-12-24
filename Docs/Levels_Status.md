# MobileTacticalFPS — Bölüm Görsel & Test Durumu (Option A Stilize Low-Poly)

Tüm bölümler `Level01_MineAmbush` (altın şablon, `main` commit `4cd317b`) kalite çıtasına yükseltilirken her bölüm kendi atmosferi, saati ve görev kimliğini korur.

| Bölüm | Sahne | Atmosfer / Saat | PC + Mobile GPU | PlayMode Testi | Durum |
|---|---|---|---|---|---|
| 1 | `Level01_MineAmbush.unity` | Puslu Çöl Şafağı | Doğrulandı | 41/41 (Regresyon: Aşama 0) | Altın Şablon (Dokunulmadı) |
| 2 | `Level02_RpgConvoy.unity` | Altın Sabah Kanyonu | 6/6 PNG Temiz | 2/2 Geçti (`Level02_`) | Tamamlandı |
| 3 | `Level03_DroneDefense.unity` | Öğle Çöl Karakolu | 6/6 PNG Temiz | 1/1 Geçti (`Level03_`) | Tamamlandı |
| 4 | `Level04_HelicopterDown.unity` | Öğleden Sonra Kızıl Kanyon | 6/6 PNG Temiz | 1/1 Geçti (`Level04_`) | Tamamlandı |
| 5 | `Level05_BixiAntiAir.unity` | İkindi Hava Üssü | 6/6 PNG Temiz | 1/1 Geçti (`Level05_`) | Tamamlandı |
| 6 | `Level06_ConvoyInfantry.unity` | Gün Batımı Vadisi | 6/6 PNG Temiz | 2/2 Geçti (`Level06_`, `PlayerHealth_`) | Tamamlandı |
| 7 | `Level07_CombinedArms.unity` | Alacakaranlık Kanyonu | Bekliyor | Bekliyor | Çalışılıyor |
| 8 | `Level08_HangarRaid.unity` | Ay Işıklı Gece Çöl Üssü | Bekliyor | Bekliyor | Bekliyor |

## Öne Çıkan Ortak İyileştirmeler
- **Aşama 0 (`a0583f7`):** Paylaşımlı `StylizedLevelKit.cs`, `RocketProjectile` şok dalgası + 3D krater, `AirTarget` metal kıvılcım/hitmarker/hasar dumanı/düşüş krateri, `EmplacementWeapon` namlu ışığı/FOV vuruşu/isabet kıvılcımı, `EnemyAssaultDirector` Türkçe gizlilik etiketleri, `Level01_EarlyAlarm` test stabilizasyonu.
- **Level 2:** `OverlookRidge_Slab` z-fighting ayrımı, eğimli sabah güneşi, 3 katmanlı ufuk dağları, 3D bulutlar, kesintisiz kalınlaştırılmış elektrik hatları, farlı konvoy araçları, gözetleme kulesi/projektör/nöbetçi. **Kritik bug fix:** `RocketProjectile.TryGetHullBounds` artık `Headlight_Beam_*` (24m), `Taillight_*`, `ParticleSystemRenderer`, `TrailRenderer` ve `LineRenderer` meshlerini araç gövdesine dahil etmiyor.
- **Level 3:** Öğle güneşi yüksek kontrastlı çöl karakolu (`84×84` fasetli arazi), açık gökyüzü kubbeli beton helipad + 4 alçak siper, kaideli çadır/telsiz istasyonu (`Radio_Pad` `4.6×7.6m`), 3 katmanlı ufuk dağları, 3D bulutlar, elektrik hattı ve `Tower_BeaconMast` üstünde havada durmayan kırmızı havacılık feneri (`StylizedLevelKit.cs` ortak düzeltme). `6/6` saldırı dronu + stilize ortam `Phase3PlayModeTests` doğrulaması geçti.
- **Level 4:** Kızıl bakır kanyon öğleden sonra atmosferi (`84×84` fasetli arazi, eğik güneş `32°/138°`), z-fighting olmayan `0.18m` yükseltilmiş `Ridge_ConcretePad`, vadi tabanında çadırlar/telsiz istasyonu/gözetleme kulesi (`addSentry: false`), vadi içine sığdırılmış Chaikin patika, telsiz çatısına tam oturan `Feeder_Radio` kablosu ve EditMode'da gökyüzü rotasına konumlandırılmış `Target_Helicopter_001`. PC+Mobile `6/6` PNG temiz. **Kritik ortak bug fix:** `StylizedLevelKit.AddInvisibleWall` sınır duvarları Layer 2 (`Ignore Raycast`) üzerine taşındı ve `WeaponController`, `RocketProjectile`, `EmplacementWeapon` raycast maskeleri `~Physics.IgnoreRaycastLayer` ile güncellendi (oyuncu sınırda sıkışmaz ama atış/RPG görünmez duvara çarpmaz).
- **Level 5:** Geniş ikindi çöl hava üssü (`96×80` fasetli arazi, sis `95..360m`, yüksek bulutlar `y=128m`), `260m` boyalı uçak pisti + piano-key eşikler, 2 havacılık fenerli gözetleme kulesi (`addSentry: false`), kaideli 3 çadır + telsiz istasyonu, kesintisiz enerji hattı, `BixiTurret` için engelsiz `AA_ConcretePad`, `5` F-16 uçağı EditMode formasyon yerleşimi ve `Phase3PlayModeTests` `2→5` hedef hizalaması. PC+Mobile `6/6` PNG temiz.
- **Level 6:** Turuncu-gül gün batımı vadisi (`84×72` fasetli arazi, eğik güneş `14°/134°`), `ConvoySpline` boyunca temiz mat asfalt karayolu, özel `NavMeshSurface_L06` (`PhysicsColliders`) üzerine oturtulmuş 5 asker, farlı 2 Hummer, projektör halkalı gözetleme kulesi (`addSentry: false`), RPG-7 atış açısını kesmeyen alçaltılmış/genişletilmiş sırt siperleri (`x=±5.6, h=0.68m`) ve `Player.maxHealth=135f` korunarak `Phase4PlayModeTests` güncellemeleri (`PlayerHpText` `"CAN: {hp}"` + RPG `54 m/s, 1.4 g` balistik). PC+Mobile `6/6` PNG temiz, `2/2` test geçti.
