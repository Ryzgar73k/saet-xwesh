# Level 01 Altın Şablon Notları (Level 2–9 İçin Referans)

Level 01 (`Level01_MineAmbush`), sonraki bölümlere temel teşkil eden doğrulanmış taktik FPS şablonudur.
Tüm çekirdek sistemler modülerdir ve yeni sahneler tarafından otomatik miras alınır.

## 1. Ambiyans ve Aydınlatma Reçetesi (Puslu Seher / Kısıtlı Görüş)
- **Güneş:** `Directional Light`, açı `(11°, 206°, 0°)`, renk `(0.96, 0.74, 0.60)`, şiddet `1.12`, Soft Shadows.
- **Sis:** Linear Fog, renk `(0.26, 0.29, 0.38)`, başlangıç `34m`, bitiş `140m`.
- **Ambient (Trilight):** Sky `(0.30, 0.36, 0.50)`, Equator `(0.38, 0.34, 0.36)`, Ground `(0.22, 0.20, 0.22)`.
- **Skybox (`L01_DawnSkybox.mat`):** `_ZenithColor (0.06, 0.10, 0.22)`, `_HorizonColor (0.44, 0.35, 0.40)`, `_SunSize 0.00025`, `_SunGlow 0.55`, `_Exposure 0.80`.
- **Post-Processing (`L01_PostProcessProfile.asset`):** ACES Tonemapping, Bloom (`0.42 / 0.95`), Vignette (`0.26 / 0.38`), ColorAdjustments (`postExposure 0.18, contrast 10, saturation -5`).
- **Odak Işıkları:** Kule projektör hüzmeleri (`SearchlightBeam.shader`, `fogAtten * 0.52`), Hummer far lensleri + konileri + `LightShadows.None` spot (imha olunca söner), düşük menzilli gölgesiz sıcak amber kamp fenerleri.

## 2. Çevre & Prop Disiplini
- **Sıfır Dev Toprak Kutusu:** Görüş kesen sırtlar ve kanyon yamaçları `GroundHeight()` içinde `RidgeBump()` ile organik Terrain olarak üretilir (`step = 2.5f`).
- **Prefab Seçim Kuralları:**
  - Kayalık: `PT_Generic_Rock_01` / `PT_River_Rock_Pile_02` (dikilitaş/runik `PT_Menhir_Rock_02` ve parlak kristalli `PT_Ore_Rock_01` KULLANILMAZ!).
  - Ağaç: yalnızca zemine oturan `PT_Pine_Tree_03_dead` (`-0.35m` gömülü); pivotu havada kalan `dead_cut` KULLANILMAZ!
  - Bariyer: `Barrier_006`, `Barrier_007`, `Barrier_008`, `Hedgehog_001` (neon yeşil `Barrier_004` KULLANILMAZ!).
- **Düşman Silueti:** `EnemySoldier_LowPoly.prefab` V2 (yuvarlak kafa+kask siperliği, omuz pedi, göğüs cepleri, kemer, sırt çantası, dizlik).
- **Siper & Yol Bitişi:** Detonation parapet üst kenarı `1.68m` (çömelirken güvenli, ayakta tam görüş). Görsel yol doğuda `Hedgehog`/`Barrier`/heyelan kayalarıyla doğal kapanır.

## 3. Oyun Hissiyatı (Game Feel) & Prosedürel Ses Katmanı
- **`CameraModeController`:** Trauma² tabanlı sinüs-toplamlı kamera sarsıntısı (unscaled-time decay, rest snap) + güvenli üst üste binen `TriggerHitStop`.
- **`ProceduralCombatAudio`:** 22.05 kHz mono runtime sentez (`BodyHit`, `HeadshotHit`, `KillConfirm`, `FootstepSand/Asphalt`, `Landing`, 3 aşamalı `ReloadClick`, `DetonatorClick`, `MetalRicochet`, `DieselEngineLoop`, `StealthTick`, `AlarmStinger`).
- **`PlayerFootstepController`:** `PlayerMotor.Start()` tarafından otomatik eklenir; mesafe bazlı yürüme/koşma/çömelme ve zemin/asfalt ayrımı.
- **`ImpactVfxSpawner`:** Havuzlu `Dirt/Concrete/Metal/Flesh` isabet partikülleri ve collider'sız önbellekli Quad yanık izi (`SpawnBlastScorch`).
- **Görsel Geri Bildirim:** `EnemySoldierAI` vurulma flinch'i, `ConvoyEncounterController` görünür konvoy mermi izi, `PlayerHudController` altın headshot / kırmızı kill hitmarker pop animasyonu, `MissionManager` görev sonu süre/gizlilik/headshot özeti ve temiz gizlilik `+25 Altın` bonusu.
- **Atmosferik Canlılık (Aşama 5):** `ConvoyVehicle` titreyen enkaz alev ışığı (`WreckFireLight`), `MinePlantingController` kurulu mayın kırmızı nabız LED'i (`ArmedBeacon`), `PreDawnDustMotes` kamerayı takip eden şafak rüzgâr tozu ve `DryFireClick` boş şarjör sesi.
- **Çatışma & Gizlilik Draması (Aşama 6–7):** `TowerSearchlight` alarmda kırmızıya dönen hüzme (`SetAlertLevel`), oyuncu & düşman dinamik namlu ışığı (gölgesiz `0.055s`), siper üstü düşman mermi kıvılcımları, baş üstü minimal `?`/`!` ikazı, taktik koşu silah pozu (`SprintPoseBlend`), fark edilmemiş askere **1-vuruş sessiz yakın dövüş indirme** (`50 × 2.2 = 110 dmg`), ve `MainMenuController` zaman/ses güvenlik sıfırlaması.

## 4. Aşama 8–11 Gelişmiş Görsel, Gunplay & Taktik Katmanı
- **Taktiksel Mayın Halkaları & Patlama VFX (Aşama 8):** Düz sarı silindirler yerine `L01_MineSiteRing.asset` içi boş çift halka + kardinal çentikler + kalın numaralar (`SiteNumber`); `MineSiteGroundMarker` aktif hedef için yumuşak amber nabız ve imha sonrası temiz gizleme. `ImpactVfxSpawner` 128×128 korlu çatlak krater (`SpawnBlastScorch`, `+0.095m`) ve genişleyen yumuşak şok dalgası + 42m gölgesiz patlama flaşı (`SpawnBlastShockwave`). `WeaponData_AK74` ADS yüksekliği (`y: -0.041`) nişangâh merkezine GPU çekimiyle doğrulandı.
- **Mimari Siperler, Yol Banketleri & Kanyon Ufku (Aşama 9):** Tüm beton siperlere `DressConcreteWall` ile başlık/pilaster/kaide (parapet tepe yüksekliği `1.68m` korunarak); `EastExit_Bunker` köşe payandaları, çelik mazgallar, çatı kum torbası, anten ve sıcak iç ışık; `Extraction_GateGantry` çelik üst kiriş + uyarı lambaları; `Road_GravelShoulder` + çatlak/lastik izi aşınma dokuları; 360° iki katmanlı doğal kanyon sırtı ufuk halkası (`L01_Horizon_RidgeInner/Outer`).
- **Derin Gunplay & Prosedürel Ses (Aşama 10):** `EnemySoldierAI` mermi/patlama yönünün tersine devrilme + yere düşme toz efekti; `WeaponController` AK-74 pirinç kovan fırlatma + gecikmeli metal çınlama, namlu dumanı ve çömelirken sakinleşen ADS nefes salınımı; `ProceduralCombatAudio` genişletmesi (`WeaponSwitch`, `CrouchRustle`, `ShellPing`, düşük can `Heartbeat`, `ReconPing`).
- **Taktik Derinlik (Aşama 11):** Gözlem fazında (`Observe`) bakış açısına giren kule ve konvoy araçlarını işaretleyen dünya-uzayı elmas etiketler (`MissionPresentationController.TryTagReconTarget`, Faz 6+ temizlenir); siper arkasına kaçan oyuncuya yönelik düşman bastırma atışı (`EnemySoldierAI.FireSuppressiveShot`).

## 5. Aşama 12–13 Atmosfer, Hissiyat & Temizlik
- **Ufuk Kanyon Sırtları & Kamera/Ses Cila (Aşama 12):** `BuildRidgeRing` üçgen sarım yönü vadi içine çevrilerek 360° iki katmanlı dağ silueti PC ve Mobile URP'de görünür hâle getirildi; zırhlı araç sekme HUD uyarısı (`"ZIRHLI ARAÇ · MAYIN KULLAN"`), iniş kamera esnemesi (`CameraModeController.TriggerLandingDip`), telsiz açılış klik sesi (`RadioSquelch`) ve görev zafer/yenilgi sesleri eklendi.
- **Konvoy Tozu & Sıfır CS0618 Uyarısı (Aşama 13):** `ConvoyVehicle` hareket hâlindeyken arka tekerleklerden çöl tozu çıkarır ve patlama/kaçışta keser; `MissionSequenceController` ve `ConvoyEncounterController` içindeki eski `FindObjectsSortMode` çağrıları temizlendi.

## 6. Aşama 14–16 Atmosfer, Hissiyat & Playtest Düzeltmeleri
- **Nefes Alan Çöl Rüzgârı & Kule Havacılık İkazları (Aşama 14):** `DryWindGustModulator` rüzgâr sesini düşük frekanslı dalgalarla hacim/perde olarak modüle eder (`AudioVolumeBinder` baz değerine saygılı). Her iki gözetleme kulesinin projektör gövdesinde `MaterialPropertyBlock` kullanan yanıp sönen kırmızı havacılık ikaz lambaları (`BlinkingBeaconVisual`, `L01_TowerBeacon.mat`).
- **Mayın Kurma & Görev Geçiş Hissiyatı (Aşama 14):** `MinePlantingController.TryPlantMine` anında hafif kamera darbesi (`TriggerLandingDip(0.28f)`) ve küçük beton toz efekti; `MissionHudController.SetObjectivePhase` yeni göreve geçerken 0.28s altın renk/ölçek nabzı; `Assets/_Game/Scripts/` içinde `0` adet `CS0618` obsolete API uyarısı (`PlaytestBot.cs` dahil; yalnızca 8 önemsiz eski `CS0414` alanı kaldı).
- **Playtest Düzeltmeleri (Aşama 16):**
  - Krater raycast'i (`ImpactVfxSpawner.TrySampleGround`) araç/asker/oyuncu collider'larını atlayarak doğrudan asfalta oturur (`y ≈ 0.068m`, koyu yanık çukur + 5 moloz parçası).
  - Tehdit uyarısı sırasında yön oku gizlenir ve `"ROTADAN UZAKLAŞTIN"` bastırılır; siper duvarının sol/sağ iki ucundan kaçış serbesttir (`Cover` kabul yarıçapı `6.5m`).
  - Görev işareti dönen camgöbeği elmas + dikey ışık sütunu (`ObjectiveBeaconVisual`), kamp ışıkları ise zemine oturan koyu çelik direkli ve şapkalı lamba oldu.
  - Gözlem fazı (`Observe`): 2.8s yönlendirmeli kamera + 1.0s onay ve örtülü koridorda doğuya yürürken tamamlanabilirlik.
  - Hummer `groundSnapOffset = 0.055f`, `East_Generator` düz zemine taşındı, `Bunker_Mortar` sığınak dışına alındı, tüm duvar/pilaster prop çakışmaları ayrıldı.

## 7. Aşama 17 — A Stili Modern Stilize Low-Poly Görsel Yenilemesi
- **Özel URP 17 Vertex-Color Shader (`Assets/_Game/Shaders/StylizedLowPolyTerrain.shader`):** `MobileTacticalFPS/StylizedLowPolyTerrain` — `ForwardLit` (`_FORWARD_PLUS` + `_CLUSTER_LIGHT_LOOP` + fog + yumuşak/sert gölge), `ShadowCaster` ve `SearchlightBeam` yumuşak derinlik kesimi için `DepthOnly` pass; gölge tabanını soğuk arduvaz-mavi (`_ShadowTint: 0.18, 0.22, 0.35`) tutar.
- **Fasetli Low-Poly Arazi (`BuildTerrain`):** `94×88` (`step = 3.5m`, `16.544` üçgen / `49.632` paylaşımsız vertex `< 65535`). Yüzey normali ve yüksekliğe göre sıcak kum `(0.80, 0.68, 0.52)` -> pişmiş toprak `(0.58, 0.44, 0.37)` -> arduvaz kaya `(0.38, 0.36, 0.43)` -> yüksek sırt `(0.68, 0.53, 0.43)` + deterministik üçgen başı `±0.024` ton farkı.
- **Dokusuz Stilize Materyal Paleti & Temiz Yol:** `L01_Ground` dışındaki tüm mimari/yol yüzeyleri dokusuz `StylizedFlatMaterial` kullanır. Noktalı `Decal_TireTrack`/`Decal_Crack` yol aşınma dokuları tamamen kaldırıldı; yerine mat koyu asfalt `(0.24, 0.26, 0.30)`, kenarlara boyalı kırık beyaz çizgi (`Road_EdgeLine_L/R`, `0.14m`), sıcak kenar şeridi ve asfaltın üstüne taşmaması için yükseklik kelepçesi (`maxShoulderY`) eklendi. Tüm düz yol/patika şeritlerinde öz-gölgeleme kapatıldı.
- **Kaya, Ufuk, Asker & Tahliye Kapısı:** Sahne içi `RockCluster`/kaya kopyaları tekdüze `L01_StylizedRock` materyali alır (paylaşılan prefablar değiştirilmez); 360° iki katmanlı ufuk sırtları (`L01_Horizon_RidgeInner/Outer`) paylaşımsız fasetli hâle getirildi; `EnemySoldier` mat paleti her rebuild'de tazelenir; `Extraction_GateGantry` kirişine zeytin-amber şerit eklendi; `Bunker_Barrel` yamaçtan düz alana çekildi ve `Extraction_RadioStation` zemine oturtuldu.
- **Aydınlatma (Stilize Şafak):** Güneş `(14°, 206°, 0°)`, `(1.0, 0.80, 0.62)`, şiddet `1.38`; Linear fog `(0.31, 0.34, 0.46)` `38..148m`; Trilight Sky `(0.36, 0.44, 0.64)` / Eq `(0.46, 0.40, 0.48)` / Ground `(0.26, 0.25, 0.32)`; Post-Process ACES, Bloom `0.38/0.98`, Vignette `0.22/0.40`, ColorAdjustments `postExposure 0.14, contrast 14, saturation 8`.

## 8. Aşama 18–19 — Katmanlı Kanyon, Otoyol Hikâyeleştirmesi & Stilize Şafak Atmosferi
- **Sıcak Rim Işığı & Teraslı Kanyon (Aşama 18):** `StylizedLowPolyTerrain.shader`'a yukarı bakan sırt fasetlerini yakalayan yumuşak şafak rim ışığı (`_RimColor: 1.0, 0.78, 0.54`, `_RimStrength: 0.14`) eklendi. `GroundHeight()` içinde taktiksel düz alanlar ve `(72, -8.5)` gizleme tepesi korunarak jeolojik kanyon terasları ve yatay kumtaşı katman bantları oluşturuldu.
- **3 Katmanlı Keskin Ufuk & Çok Tonlu Kayalar (Aşama 18):** `BuildRidgeRing` iki kademeli 3B fasetli dağ eteğine yükseltildi (`Horizon_RidgeNear/Inner/Outer` — üç eş merkezli halka). Sahne kaya kopyaları 3 uyumlu mat tona ayrıldı (`StylizedRock`, `StylizedRockWarm`, `StylizedRockDark`); 12 sırt üstü kaya ve 14 çöl kaktüsü (`solid: false`) eklendi.
- **Otoyol Detayları, Kavisli Patikalar & Sıfır Havada Kalma (Aşama 18):** `BuildStrip` iki Chaikin yumuşatma geçişiyle organik kıvrımlı çöl patikaları üretir (`L01_Path: 0.76, 0.65, 0.50`). `BuildHighwayDetails` tamamen collider'sız ahşap elektrik direkleri + sarkan kablolar + yansıtıcı dubalar ekler. `Insertion_FieldTent`, `Extraction_FieldTent` ve `Extraction_RadioStation` beton temel kaidelerine oturtuldu; `Ambush_SouthShelter` batı ucu taktik stencil/bağlantı kutusuyla giydirildi; lekeli `Box_022` sandıkları temiz `Box_003`/`Box_005` ile değiştirildi; `EastExit_Bunker` çatısına MG eklendi ve `EnemySoldier` mat paleti güncellendi.
- **Stilize Şafak Gökyüzü, Toz & Yükselen Patlama Dumanı (Aşama 19):** `DesertSkybox.shader` güneş yönünde sıcak şeftali-altın ufuk ışığı ve iki tonlu boyalı stilize bulut katmanları kazandı (üst mor-arduvaz / alt sıcak altın). `PreDawnDustMotes` sıcak gün ışığı tonunda yumuşak belirip kaybolur; `ImpactVfxSpawner.SpawnBlastScorch` kendi kendini 5.5s sonra temizleyen yükselen stilize duman sütunu (`SpawnBlastSmoke`) ekler; `ConvoyVehicle` tekerlek tozu sıcak okra rengine uyarlandı.

## 9. Aşama 20–23 — Çöl Paleti, 3D Bulutlar/Krater, Konvoy Paniği, Kule Nöbetçileri, Takviyeler & Çekirdek Hissiyat
- **Sıcak Çöl Paleti & Grafik Gökyüzü (Aşama 20):** Kar/soğuk hissini tamamen kaldıran okra/terakota/umber arazi paleti ve sıcak mor-kahve gölge tonu (`0.26, 0.19, 0.23`), gün doğumu güneş/hale diskli `DesertSkybox.shader`, linear sisten muaf 16 adet 3D fasetli hareketli bulut (`StylizedCloud.shader`, `SlowCloudDrift.cs`), 12 direklik kesintisiz elektrik hattı + 3 besleme kablosu (`Feeder_TowerA/B/Bunker`), tek tip kuru bitki materyalleri (`StylizedDryGrass`, `StylizedDesertSage`, `StylizedDeadWood`), kırmızı/kehribar `DangerSign_*` uyarı levhaları, ahşap `DryCreek_BridgePlanks_*` ve paletler.
- **Temiz 3D Low-Poly Krater (Aşama 20):** Küp molozlar ve bulanık bitmap yerine `ImpactVfxSpawner.SpawnBlastScorch` ile 14 kenarlı düz gölgeli 3D çanak krater (`groundNormal * 0.085f`, yol çizgisini temiz örter, `y < 0.35m`).
- **Konvoy Panik Kaçışı & Kule Nöbetçileri (Aşama 21):** `ConvoyVehicle` alarmda anında hızlanarak `2.40x` hedefe çıkar, bir araç patlayınca hayatta kalanlar `EnterPanicEscape(3.5f)` ile yüksek motor sesi ve yoğun toz bulutuyla kaçar (`SetAlarmSpeedMultiplier` aktif kaçışı düşürmez). Her iki gözetleme kulesi balkonunda `WatchtowerSentry` (`IDamageable`, `Tower_Sentry_A/B`, `y=+8.90m`, korkuluk içi `1.70m`) durur; açık oyuncuya 2'li seri ateş açar ve ölünce projektörü kapatır (`DisableLight`).
- **Projektör Yer Halkası, Takviye & Mobil Denge (Aşama 22):** `TowerSearchlight` dinamik `SearchlightGroundPoolRing` (collider'sız, `Sprites/Default`, `HideFlags.DontSave`, uyarıda kehribar/kırmızıya döner). `EnemySoldierAI` 14s yüksek taktik hafıza (`1.8s` hızlı rota tazeleme) ve mobil dostu Level 1 hasarı (`5.5f/mermi`). `AlarmReinforcementController` temiz gizlilikte devriye sayısını `4` (`TotalTargets = 7`) korur; alarm sonrası 2.2s gecikmeyle doğudan 2 pasif takviye (`AlarmReinforcement_1/2`) sürer. `ConvoyEncounterController` anlaşılır gizlilik HUD etiketleri (`GİZLİ · SİPERDE`, `GİZLİ · AÇIKTA`, `ŞÜPHELİ · SİPERE GİR`, `ALARM · TAKVİYE AKTİF`, `ALARM · KONVOY KAÇIYOR`).
- **Çekirdek Karakter, Kamera & Silah Hissiyatı (Aşama 23):**
  - `PlayerMotor`: Keskin dur-kalk/siper çıkış tepkisi (`groundAcceleration = 24f`, `groundDeceleration = 30f`, `crouchSpeed = 2.85f`).
  - `CameraModeController`: Strafe yana yatma (`maxStrafeTiltDegrees = 1.15f`, ADS'de sıfırlanır), yürüme/koşma dikey kamera salınımı (`0.022m / 0.036m`, ADS'de `%15`, `cameraPivot` üstünde uygulanır), ateş anı FOV vuruşu (`TriggerFireFovKick`, `14f/s` sönümleme).
  - `WeaponController`: Çömelme geri tepme bonusu (`0.72x`), ateş FOV vuruşu (`0.85°` tüfek / `1.8°` roket) ve `0.24s` pürüzsüz silah çekiş kalkışı (`DrawPoseBlend`).

## 10. PC + Mobil URP & Doğrulama Standardı
- `Mobile_RPAsset` (`ShadowDistance: 80`, `AdditionalLightsShadowmapResolution: 1024`) ve `PC_RPAsset` (`ShadowDistance: 95`) her görsel değişiklikte GPU çekimleriyle birlikte doğrulanır (`ProjectSettings/GraphicsSettings.asset` değiştirilmez; geçici çekimler `QualitySettings.renderPipeline` kullanır).
- Static dekorasyonlarda `BatchingStatic` (`NavMeshSurface` zaten `PhysicsColliders` toplar; `NavigationStatic` gereksiz uyarı üretmez).
- Her aşama sonunda 0 derleme hatası + PlayMode test suite (`Level01_|Phase4_1ControlsFixTests`, güncel: **44/44 Passed** — 38 eski + 3 yeni V2 + 3 kontrol; ek olarak `Observe` regresyonu L1–L8 **9/9 Passed**) ve temiz lokal commit.

## 11. Level 1 V2 Altın Şablon (Dal: `feat/level01-v2-gold-template`)
- **3 Ayrışan Bölge & Mimari Landmarklar (`Level01FullRebuildBuilder.BuildLevel01V2Landmarks`):**
  - **Bölge 1 — Kanyon Sızma Boğazı (`Spawn → Approach → Lookout`):** 7 su geçirmez prosedürel mesa uçurumu (`Zone1_Cliff_0..6`), yürüyüş hattını üstten çerçeveleyen `Canyon_OverheadFootbridge`, düz kuzey bankette `DryCreek_Wreck_01` (havada kalan `ScorchApron` diski kaldırıldı) ve açık görüş hatlı `Lookout_V2_FlankL/R` bariyerleri.
  - **Bölge 2 — Kontrol Kapılı Pusu Boğazı (`Lookout → Killzone → Cover`):** Konvoya tam yatay/dikey açıklık veren `CheckpointGantry_West/East` (9.6m+2.8m genişlik, 6.4m yükseklik), `Zone2_Cliff_0..3`, `Killzone_FuelDepot`, `Killzone_RadarArray` (yanıp sönen havacılık ikazı) ve `Killzone_RoadsideWreck`.
  - **Bölge 3 — Tahkimatlı Doğu Karakolu & Tahliye Avlusu:** `Outpost_FuelDepot`, avluya bakan pencereli/kapılı/sundurmali `Outpost_Barracks_N` ve `Outpost_Command_S` (derinleştirilmiş temel kaideleri), `Outpost_RadarArray`, `Courtyard_Cover_*` kademeli siperleri, `Extraction_WallBack` ve `Extraction_ParkedHummer`.
- **Paylaşımlı V2 Kiti (`StylizedLevelKit.cs`, Level 2–8 yayılımına hazır):** `BuildFacetedMesaMesh` / `PlaceStylizedCliff` (içi boş `ThirdParty` `Cliff 1..7` yerine kapalı 3 kademeli desert mesa), `BuildCheckpointGantry`, `BuildFuelTankBattery`, `BuildRadarCommsArray`, `PlaceBurnedVehicleWreck`, `BuildCanyonFootbridge`, `BuildFortifiedOutpostBlock` (tüm yamaç temelleri derinleştirilmiş `y=-1.10..-1.25`, `h=3.00..3.50`).
- **Akıcı Görev Temposu (`Level01MissionFlowBuilder.cs` & `MissionPresentationController.cs`):**
  - Açılış `ReachPoint`: `lockUntilRadioEnds = false` (oyuncu hareketi dondurulmaz).
  - `Observe`: `cameraFocusSeconds = 0f`, `holdSeconds = 0.65f` (serbest bakış). `MissionPresentationController.OnPhaseEntered` artık yalnızca `phase.cameraFocusSeconds > 0f` olduğunda `SetMissionFocus` çağırarak `CameraModeController`'ın `0.1sn` taban kilidini tetiklemez.
  - `PlantMines`: `plantSitesInOrder = false` (3 mayın noktasına serbest sırada yerleştirme).
- **Yeni V2 PlayMode Testleri (`Phase2PlayModeTests.cs`):**
  - `Level01_V2_NoOpeningMovementOrCameraLock_AndFreeOrderMinePlanting`
  - `Level01_V2_ArchitecturalLandmarks_ExistWithCleanShadersAndNavMesh`
  - `Level01_V2_ConvoyPassesUnderCheckpointsCleanly`
- **Doğrulama:** PC Forward+ & Mobile Forward olmak üzere **6 açı × 2 preset = 12 GPU ekran görüntüsü** görsel olarak incelendi (`DryCreek_Wreck_01` düz kuzey bankete taşındı ve `ScorchApron` kaldırıldı, `Outpost_Command_S` avluya döndürüldü, `FuelPad`/`RadarPad`/`Foundation` derinleştirildi).

## 12. V3 Ultra-Detail Kit & Kalıcı HUD Onarımı (Tüm 8 Bölüm)
- **Kalıcı HUD Kök Neden Onarımı ([HudFontRepairUtility.cs](Assets/_Game/Editor/HudFontRepairUtility.cs), `MissionFlowKit.cs`, `Level01MissionFlowBuilder.cs`, `MissionPresentationController.cs`):**
  - `Assets/_Game/Fonts/SegoeUI SDF.asset` dinamik modda `1×1` boş atlas ve `0` glif içeriyordu (tüm HUD yazılarının görünmez olmasının gerçek nedeni). Asset GUID korunarak **statik `1024×1024` SDF atlas** (ASCII + tam Türkçe karakterler + HUD sembolleri) ve `LiberationSans SDF - Fallback` bağlandı. **Artık `SegoeUI SDF.asset` git üzerinde geri alınmaz, doğrudan commit edilir.**
  - `RadioSubtitle`, `MissionRouteText` ve `MissionRouteArrow`, `ResultLayer` öncesine taşındı, `CanvasGroup` ile `MissionHudController.hudIsolationGroups` listesine eklendi ve `RadioSubtitle` arkasına koyu cam okunurluk kartı (`Tactical_GlassCard`) eklendi (`SetSubtitleVisible` ile senkron).
  - `MissionTitle` ve `ObjectiveProgress` `Truncate` + auto-size (`12..22 / 20`) ile taşma/ellipsis uyarıları temizlendi.
- **10 Yeni Paylaşımlı V3 Detay İnşa Metodu (`StylizedLevelKit.cs`):** `BuildSandbagEmplacement`, `BuildShippingContainer`, `BuildConcreteTWallSegment`, `BuildSolarRelayTower`, `BuildCamoCanopyShelter`, `BuildSupplyDepotCluster`, `BuildRoadsideGuardPost`, `BuildCanyonRockRibsAndScree`, `BuildTacticalSpotlightMast`, `BuildDestroyedTankHulk` (tüm yamaç kaideleri derinleştirilmiş `y=-1.05..-1.45`, `h=2.40..3.20`).
- **Level 1 V3 İyileştirmeleri:** Kanyon yamaçlarına yoğun `Z1_GorgeScree`/`Z2_CliffTalus`/`Z3_EastRimScree`, takviyeli kamp/köprü/gözlem kum torbaları, `CheckpointGantry_West` (`12.6m` genişlik, `CheckpointPost_West` `-54.5`'te), doğu karakol T-duvar çevre + konteyner CQB koridorları + `Extraction_MotorPoolCanopy` + `EastApproach_TankHulk`.
- **Doğrulama:** Canlı PlayMode HUD çekimleri (`hud_l01_fixed.png`, `hud_l02_fixed.png`, `hud_l08_fixed.png`) ve **82/82 hedef PlayMode testi** geçti (`0` fail).
