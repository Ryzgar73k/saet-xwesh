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

## 7. PC + Mobil URP & Doğrulama Standardı
- `Mobile_RPAsset` (`ShadowDistance: 80`, `AdditionalLightsShadowmapResolution: 1024`) ve `PC_RPAsset` (`ShadowDistance: 95`) her görsel değişiklikte GPU çekimleriyle birlikte doğrulanır (`ProjectSettings/GraphicsSettings.asset` değiştirilmez; geçici çekimler `QualitySettings.renderPipeline` kullanır).
- Static dekorasyonlarda `BatchingStatic` (`NavMeshSurface` zaten `PhysicsColliders` toplar; `NavigationStatic` gereksiz uyarı üretmez).
- Her aşama sonunda 0 derleme hatası + PlayMode test suite (`Level01_|Phase4_1ControlsFixTests`, güncel: **38/38 Passed**) ve temiz lokal commit.
