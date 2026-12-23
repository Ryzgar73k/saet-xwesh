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

## 4. PC + Mobil URP & Doğrulama Standardı
- `Mobile_RPAsset` (`ShadowDistance: 80`, `AdditionalLightsShadowmapResolution: 1024`) ve `PC_RPAsset` (`ShadowDistance: 95`) her görsel değişiklikte GPU çekimleriyle birlikte doğrulanır.
- Static dekorasyonlarda `BatchingStatic` (`NavMeshSurface` zaten `PhysicsColliders` toplar; `NavigationStatic` gereksiz uyarı üretmez).
- Her aşama sonunda 0 derleme hatası + PlayMode test suite (`Level01_|Phase4_1ControlsFixTests`, hedef: **30/30 Passed**) ve temiz lokal commit.
