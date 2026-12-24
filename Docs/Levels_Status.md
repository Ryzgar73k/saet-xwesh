# MobileTacticalFPS — Bölüm Görsel & Test Durumu (Option A Stilize Low-Poly)

Tüm bölümler `Level01_MineAmbush` (altın şablon, `main` commit `4cd317b`) kalite çıtasına yükseltilirken her bölüm kendi atmosferi, saati ve görev kimliğini korur.

| Bölüm | Sahne | Atmosfer / Saat | PC + Mobile GPU | PlayMode Testi | Commit | Durum |
|---|---|---|---|---|---|---|
| 1 | `Level01_MineAmbush.unity` | Puslu Çöl Şafağı | Doğrulandı | 38/38 + 2 (`Phase2PlayModeTests`: 40/40) | `4cd317b` | Altın Şablon (Dokunulmadı) |
| 2 | `Level02_RpgConvoy.unity` | Altın Sabah Kanyonu | 6/6 PNG Temiz | 2/2 Geçti (`Level02_`) | `93bc226` | Tamamlandı |
| 3 | `Level03_DroneDefense.unity` | Öğle Çöl Karakolu | 6/6 PNG Temiz | 1/1 Geçti (`Level03_`) | `951f1ae` | Tamamlandı |
| 4 | `Level04_HelicopterDown.unity` | Öğleden Sonra Kızıl Kanyon | 6/6 PNG Temiz | 1/1 Geçti (`Level04_`) | `cf10de8` | Tamamlandı |
| 5 | `Level05_BixiAntiAir.unity` | İkindi Hava Üssü | 6/6 PNG Temiz | 1/1 Geçti (`Level05_`) | `1b08b5f` | Tamamlandı |
| 6 | `Level06_ConvoyInfantry.unity` | Gün Batımı Vadisi | 6/6 PNG Temiz | 2/2 Geçti (`Level06_`, `PlayerHealth_`) | `2ee275d` | Tamamlandı |
| 7 | `Level07_CombinedArms.unity` | Alacakaranlık Kanyonu | 6/6 PNG Temiz | 1/1 Geçti (`Level07_`) | `e3c4951` | Tamamlandı |
| 8 | `Level08_HangarRaid.unity` | Ay Işıklı Gece Çöl Üssü | 6/6 PNG Temiz | 1/1 Geçti (`Level08_`) | `8a1e65a` | Tamamlandı |

## Final Tam Paket Doğrulaması (`feat/levels-2-8-polish`)
- **`Phase2PlayModeTests`:** `40/40` geçti (`Level01_` + `Level02_`, `test_final.xml`)
- **`Phase3PlayModeTests`:** `3/3` geçti (`Level03_`, `Level04_`, `Level05_`, `test_final.xml`)
- **`Phase4_1ControlsFixTests`:** `3/3` geçti (`test_final.xml`)
- **`Phase4PlayModeTests`:** `5/5` geçti (`Level06_`, `PlayerHealth_`, `Level07_`, `Level08_` `test_final.xml` + `MainMenu_` `test_mainmenu_final.xml` — `FadeToPage` beklemesi düzeltildi)
- **Toplam Doğrulanan:** **`51/51` PlayMode testi geçti (`0` fail)**
- **Korunan Dosyalar:** `ProjectSettings/GraphicsSettings.asset`, `Assets/_Game/Scenes/Level01_MineAmbush.unity`, `Assets/_Game/Fonts/SegoeUI SDF.asset` (geri alındı). Geçici `*Temp*` scriptleri temizlendi.

## Öne Çıkan Ortak İyileştirmeler
- **Aşama 0 (`a0583f7`):** Paylaşımlı `StylizedLevelKit.cs`, `RocketProjectile` şok dalgası + 3D krater, `AirTarget` metal kıvılcım/hitmarker/hasar dumanı/düşüş krateri, `EmplacementWeapon` namlu ışığı/FOV vuruşu/isabet kıvılcımı, `EnemyAssaultDirector` Türkçe gizlilik etiketleri, `Level01_EarlyAlarm` test stabilizasyonu.
- **Level 2:** `OverlookRidge_Slab` z-fighting ayrımı, eğimli sabah güneşi, 3 katmanlı ufuk dağları, 3D bulutlar, kesintisiz kalınlaştırılmış elektrik hatları, farlı konvoy araçları, gözetleme kulesi/projektör/nöbetçi. **Kritik bug fix:** `RocketProjectile.TryGetHullBounds` artık `Headlight_Beam_*` (24m), `Taillight_*`, `ParticleSystemRenderer`, `TrailRenderer` ve `LineRenderer` meshlerini araç gövdesine dahil etmiyor.
- **Level 3:** Öğle güneşi yüksek kontrastlı çöl karakolu (`84×84` fasetli arazi), açık gökyüzü kubbeli beton helipad + 4 alçak siper, kaideli çadır/telsiz istasyonu (`Radio_Pad` `4.6×7.6m`), 3 katmanlı ufuk dağları, 3D bulutlar, elektrik hattı ve `Tower_BeaconMast` üstünde havada durmayan kırmızı havacılık feneri (`StylizedLevelKit.cs` ortak düzeltme). `6/6` saldırı dronu + stilize ortam `Phase3PlayModeTests` doğrulaması geçti.
- **Level 4:** Kızıl bakır kanyon öğleden sonra atmosferi (`84×84` fasetli arazi, eğik güneş `32°/138°`), z-fighting olmayan `0.18m` yükseltilmiş `Ridge_ConcretePad`, vadi tabanında çadırlar/telsiz istasyonu/gözetleme kulesi (`addSentry: false`), vadi içine sığdırılmış Chaikin patika, telsiz çatısına tam oturan `Feeder_Radio` kablosu ve EditMode'da gökyüzü rotasına konumlandırılmış `Target_Helicopter_001`. PC+Mobile `6/6` PNG temiz. **Kritik ortak bug fix:** `StylizedLevelKit.AddInvisibleWall` sınır duvarları Layer 2 (`Ignore Raycast`) üzerine taşındı ve `WeaponController`, `RocketProjectile`, `EmplacementWeapon` raycast maskeleri `~Physics.IgnoreRaycastLayer` ile güncellendi (oyuncu sınırda sıkışmaz ama atış/RPG görünmez duvara çarpmaz).
- **Level 5:** Geniş ikindi çöl hava üssü (`96×80` fasetli arazi, sis `95..360m`, yüksek bulutlar `y=128m`), `260m` boyalı uçak pisti + piano-key eşikler, 2 havacılık fenerli gözetleme kulesi (`addSentry: false`), kaideli 3 çadır + telsiz istasyonu, kesintisiz enerji hattı, `BixiTurret` için engelsiz `AA_ConcretePad`, `5` F-16 uçağı EditMode formasyon yerleşimi ve `Phase3PlayModeTests` `2→5` hedef hizalaması. PC+Mobile `6/6` PNG temiz.
- **Level 6:** Turuncu-gül gün batımı vadisi (`84×72` fasetli arazi, eğik güneş `14°/134°`), `ConvoySpline` boyunca temiz mat asfalt karayolu, özel `NavMeshSurface_L06` (`PhysicsColliders`) üzerine oturtulmuş 5 asker, farlı 2 Hummer, projektör halkalı gözetleme kulesi (`addSentry: false`), RPG-7 atış açısını kesmeyen alçaltılmış/genişletilmiş sırt siperleri (`x=±5.6, h=0.68m`) ve `Player.maxHealth=135f` korunarak `Phase4PlayModeTests` güncellemeleri (`PlayerHpText` `"CAN: {hp}"` + RPG `54 m/s, 1.4 g` balistik). PC+Mobile `6/6` PNG temiz, `2/2` test geçti.
- **Level 7:** İndigo-kehribar alacakaranlık kanyonu (`84×76` fasetli arazi, eğik güneş `12°/136°`), `GroundConvoySpline` karayolu, ikiz projektör halkalı gözetleme kulesi (`addSentry: false`), farlı 3 konvoy aracı + gökyüzü rotalı eskort helikopter, yeniden bake edilmiş `NavMeshSurface_L7` üzerinde 5 `Enemies_L7` askeri (`9` hedef), `LevelConfig_07` özet ve `Phase4PlayModeTests` (çift `WaitForFixedUpdate` hız senkronu + 2 iterasyonlu balistik önleme) güncellemeleri. PC+Mobile `6/6` PNG temiz, `1/1` test geçti.
- **Level 8:** Ay ışıklı gece çöl üssü finali (`84×80` fasetli arazi, `apronDepression` z-fighting önleyici çökertme), `10×5.2m` geniş kapılı stilize low-poly hangar (çatı havalandırmaları, çelik kirişler, uyarı linteli, sıcak sodyum iç aydınlatma, NE köşede yerel koordinatlı `Hangar_ParkedHummerProp`), ikiz projektör halkalı gözetleme kulesi (`addSentry: false`), kesintisiz elektrik hatları, birleşik iç/dış `NavMeshSurface_L08` (`(0,0,-11)→(0,0,32)` `PathComplete`, `EntranceA/B onNavMesh=True`), `LevelConfig_08.nextSceneName` temizlendi ve 3 aşamalı `HangarCaptureZone` baskın testi (`8` başlangıç askeri + ele geçirme + karşı saldırı dalgası + `MainMenuButton`) güncellendi. PC+Mobile `6/6` PNG temiz, `1/1` test geçti.
