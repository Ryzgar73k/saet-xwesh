# Changelog

Bu projedeki tüm önemli değişiklikler bu dosyada tutulur.
Sürümler GitHub release tag'leriyle eşleşir.

---

## [v0.4.1] — Phase 4.1 · Telefon Kontrol Düzeltmeleri

Commit: [`98f683f`](https://github.com/Ryzgar73k/saet-xwesh/commit/98f683f) · Tag: `v0.4.0-phase4` (güncellendi) · APK: `MobileTacticalFPS_Phase4_1_ControlsFix.apk`

Telefonda test ederken çıkan 3 hata düzeltildi.

### 1. FireButton'a basıp sürükleyince kamera dönmüyordu

**Kök neden:** `Phase3SetupBuilder` / `Phase4SetupBuilder` içinde
`WireField(btn, "passDragToLook", …)` çağrılıyordu, fakat `TouchButton`
üzerindeki gerçek alan adı `forwardDragToLook`. `WireField` bilinmeyen alan
adını sessizce yutuyordu → Level 1–8'de FireButton hiç drag iletmiyordu.

**Düzeltme:**
- `TouchButton` artık `eventData.delta`'yı `TouchLookArea.AddExternalLookDelta()`
  üzerinden aynı hassasiyet hattına veriyor (opsiyonel `lookArea` referansı,
  boşsa otomatik bulunuyor; referans yoksa eski `_dragLookDelta` yedeği).
- Builder'lardaki alan adı yazım hatası düzeltildi; yeni `TouchHudBuilder`
  tüm fazlarda `forwardDragToLook` + `lookArea` bağlıyor.
- `TouchLookArea.touchSensitivity` **0.22 → 0.30** (360 px ≈ 108°, yani
  ekranın ~1/3'ü ≈ 90–120°).

### 2. Sol joystick sabitti, PUBG tarzı yüzen değildi

`VirtualJoystick`, yarı sayfayı kaplayan şeffaf `LeftMoveTouchZone` içine alındı:

- İlk dokunuşta görünür taban (`JoystickBase`) parmağın altına kayar, bölge
  içinde kırpılır (kenar boşluğu 8 px).
- `pointerId` kilitlenir → ikinci parmak hareketi/stick'i ele geçiremez.
- Hareket, **dokunma noktasından** ölçülür (kırpılmış taban merkezinden değil),
  böylece bölge köşesine dokunmak anlık hareket üretmez.
- Parmak kalkınca hareket sıfırlanır, kilit açılır, taban dinlenme pozisyonuna
  (210, 210) ve yarı saydam görünüme döner.
- Sol bölge `(0–0.45, 0–0.80)` ile sağ `TouchLookArea` `(0.45–1, 0–1)`
  çakışmıyor.

### 3. Silah modelleri ters duruyordu

Tutulan silahların görsel çocuğu 180° Y döndürüldü (namlu +Z'ye bakar), sonra
muzzle, VFX, tracer başlangıcı, roket çıkış/seyir yönü ve ADS ofsetleri
namluya göre yeniden hizalandı.

| Silah | Doğrulandığı sahne |
|---|---|
| AK-74 | Phase1_Sandbox |
| M1911 | Phase1_Sandbox |
| RPG-7 | Level02_RpgConvoy |
| Mayın (`Blast_set`) | Level01_MineAmbush |
| Levye (`crowbar`) | Level01_MineAmbush |
| Düşman AK-74 | Level06_ConvoyInfantry |

`Player.prefab` + 9 sahne (`Phase1_Sandbox`, `Level01`–`Level08`) tutarlı.
`MissingScripts = 0`, `MagentaSlots = 0`.

### Doğrulama görselleri (Game View, düzeltme sonrası)

| AK-74 | M1911 |
|---|---|
| ![AK-74](Docs/Phase4.1/held_AK74.png) | ![M1911](Docs/Phase4.1/held_M1911.png) |

| RPG-7 | Mayın |
|---|---|
| ![RPG-7](Docs/Phase4.1/held_RPG7.png) | ![Mayın](Docs/Phase4.1/held_Mine.png) |

| Levye | Düşman AK-74 |
|---|---|
| ![Levye](Docs/Phase4.1/held_Crowbar.png) | ![Düşman](Docs/Phase4.1/enemy_AK74_side.png) |

### Yan etki olarak bulunan hata: RPG Hummer'ı vurmuyordu

Hummer'ların **hiç collider'ı yoktu** (görselleri sadece mesh). Roket, doğru
namlu ucundan çıktığı için aracın arkasındaki zemine düşüyor ve yalnızca
alan hasarı veriyordu. `RocketProjectile` artık aracın görünen gövdesini
(renderer bounds) isabet proksisi olarak kullanıyor.

### Testler

| | Öncesi | Sonrası |
|---|---|---|
| Play Mode test | 12 | **15** (3 yeni) |
| Sonuç | — | **15/15 geçti, 0 hata** |

Yeni testler — `Assets/_Game/Tests/PlayMode/Phase4_1ControlsFixTests.cs`:
1. Yüzen joystick ilk dokunuşa kilitlenir, hareket eder, ikinci parmağı yok
   sayar ve bırakınca sıfırlanır.
2. FireButton sürüklemesi look delta üretir; oyuncu kamerasını ~90–120°
   çevirir ve mount'lu Bixi taretini döndürür.
3. Tutulan silahların görseli 180°, muzzle'ları ileri (+Z) bakar ve kameradan
   uzağa yönelir.

### Android derlemesi

`Builds/Android/MobileTacticalFPS_Phase4_1_ControlsFix.apk`
— IL2CPP + ARM64, 10 sahne, 34.59 MB (36.271.250 bayt), **0 hata**.

Release asset'i bu dosyayla değiştirildi; SHA256
`03d7df5c754b0b793a0f421593a5cfdb744453226ba66f465dc3f3a97c0563ef`.

---

## [v0.4.0] — Phase 4

Oyuncu canı, NavMesh piyade AI'ı, Level 6–8 (ProBuilder hangar), bölüm seçme
menüsü ve tam Android APK. Commit: `ae15b60`.
