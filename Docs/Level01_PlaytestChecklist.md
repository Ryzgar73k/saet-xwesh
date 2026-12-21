# Bölüm 1 · Mayın Pusu — oynanış kabul testi

Bu liste, Editör otomasyonunun ölçemediği oyuncu deneyimini doğrulamak içindir. Unity Play Mode'a `Level01_MineAmbush` sahnesinden gir; bölüm başından yeniden başlayarak dene. Toplam gerçek süreyi ve takıldığın aşamayı kaydet. Kuş bakışı şema: `Docs/Level01_Layout.svg` (kuzey = Z+, şemada aşağı).

## Kuş bakışı rota özeti

- **Başlangıç** (-145,-70) → kuru dere yatağı → **ara nokta** (-95,-42) → **gözlem siperi** (-47,6).
- **Mayın hattı**: gözlemden güneydeki güvenli patika üzerinden 1 (0,18), 2 (20,18), 3 (40,18) işaretli noktaları → **patlatma siperi** (24,-1.5).
- **Karşı saldırı**: doğu sığınağı askerleri (68,-5) ve (78,-10); siperin arkasından çıkar, iki noktalı devriye atar.
- **Tahliye**: nöbetçiler (102,-22) ve (114,-33), siperin arkasından çıkar, iki noktalı devriye atar; **tahliye bölgesi** doğu kapısı (124,-46). Zorunlu ara geçiş yoktur; nöbetçiler hayattayken varış görevi tamamlamaz, nöbetçiler temizlendikten sonra kuzeydoğudan, güneyden ya da batı patikasından gelmen yeterlidir.
- **Kule projektörü** (-57,-2) mayın hattını yavaşça tarar; gözlem noktası, patlatma siperi ve tahliye tarafı tarama dışındadır.
- **Görev başından devriye**: dört mevcut asker de sahnede baştan aktiftir ve iki noktalı rotasında yürür. Karşı saldırı ekibi pasif devriyededir: alarm, yakın mesafe ihlali, hasar veya kendi aşaması gelene kadar oyuncuyu algılamaz ve ateş etmez; uyandığında yürüdüğü rota görünür kalır.

## Telsiz ses eşleştirmesi

| Aşama | Klip | Konuşma (özet) |
| --- | --- | --- |
| Açılış / yaklaşma | `level01_approach.wav` | Konvoy yaklaşmadan sol patikadan gözlem noktasına ilerle. |
| Gözlem noktasına varış | `level01_lookout_arrival.wav` | Gözlem siperine ulaştın. Konvoyu gözle ve mayın hattını hazırla. |
| Gözlem | `level01_observe.wav` | Konvoyu gözle; batı virajını ve düz mayın hattını izle. Üç aracı tek vuruşta durduracağız. |
| Mayın kurma | `level01_mines.wav` | Yol üzerindeki üç işaretli noktaya birer mayın yerleştir. Araçlar aralıklı ilerleyecek. |
| Sipere dönüş | `level01_cover.wav` | Mayınlar hazır. Konvoy gelmeden sipere dön. |
| Üç araç / pusu | `level01_attack_all.wav` | Üç araç mayın hattında. Tek komutla üç mayını patlat. |
| Karşı saldırı | `level01_counterattack.wav` | Doğu sığınağından iki asker çıkıyor. Karşı saldırıyı durdur. |
| Tahliye nöbetçileri | `level01_extraction_guard.wav` | Tahliye hattında iki nöbetçi var. Onları etkisiz hale getir, sonra kapıya ilerle. |
| Çıkış | `level01_extract_clear.wav` | Hedefler durduruldu. Tahliye kapısına ilerle. |
| Alarm (görüldün) | `level01_alarm_spotted.wav` | Alarm! Fark edildin. Mayınları tamamla ve sipere çekil. |
| Alarm (erken saldırı) | `level01_alarm_early.wav` | Erken saldırı! Konvoy hızlandı. Mayınları hemen tamamla. |

Yanlış eşleşen eski `level01_attack.wav`, `level01_extract.wav` ve `level01_lookout.wav` klipleri artık hiçbir aşamaya atanmaz; yeni klipler gerçek Türkçe TTS (Microsoft Tolga) ile üretilmiş geçici kayıtlardır.

## Alarm davranışları

- **Tek sahip**: `ConvoyEncounterController` gizlilik/alarm durumunun ve gizlilik HUD'ının (`StealthMeterRoot`) tek sahibidir. Bu sahnede `EnemyAssaultDirector` yoktur; başka bir sahnede eklenirse `ConvoyEncounterController` varken HUD'a yazmaz.
- **Durumlar**: GİZLİ → ŞÜPHELİ → ALARM. Şüphe dolumu okunur bir uyarı verir (`KONVOY SENİ GÖRDÜ` / `KONVOY ATEŞ AÇIYOR`, metre dolar); görüş kesilince saniyede 0.45 azalır.
- **Konvoy görüşü**: hazırlıkta 26 m, alarm/çatışmada 32 m, 120° görüş konisi, 3.5 m yakın fark etme. Görüş hattı fiziksel engellerle (siper, sığınak, sırt) kesilir; duvar arkasından görülme olmaz.
- **Kule projektörü**: 11° dar spot, 110 m menzil, mayın hattı üzerinde yavaş salınım (yaw 70° ± 8°). Işık altında 1.4 s kalan oyuncu alarmı tetikler; gözlem, siper ve kapı bölgesi koni dışındadır.
- **Asker görüşü**: uyanık bir asker (karşı saldırı veya tahliye nöbetçisi) oyuncuyu ilk kez gördüğünde `EnemySoldierAI.OnPlayerSpotted` olayı yayılır; `ConvoyEncounterController` bunu aynı ortak alarm olarak işler (konvoy 1.45× hızlanır, mevcut karşı saldırı askerleri uyanır, telsiz/HUD `ALARMDA` olur). Pasif devriyedeki askerler algılamadığı için mayın kurarken görülmenin kaynağı konvoy veya projektördür; uyanmış bir askerin görüşü de aynı alarmı açar ve `PlantMines` aşamasını atlamaz.
- **Erken saldırı**: konvoya ateş etmek ya da hazırlık öncesi açık yola çıkmak alarmı anında açar. Konvoyun seyir hızı **1.45×** olur, vitesi beklemeden kalkar; görüş hattındaki araç 1.5 s maruz kalınca 22 hasar / 0.85 s aralıkla karşı ateş eder. Araç kaynaklı ölümde sonuç nedeni `KONVOY TARAFINDAN VURULDUN` olur.
- **Görünür asker uyarımı**: alarm anında mevcut karşı saldırı askerleri (2) pasif devriyeden çıkar, `ALARMDA` durumuna geçer ve oyuncuya doğru ilerler; yeni asker doğmaz. Tahliye nöbetçileri alarmdan etkilenmez; pasif devriyeye devam eder, kendi aşamaları veya yakınlık ihlaliyle uyanır. Devriye ajanlarının durma mesafesi 0.6 m'ye çekildiği için 3-6 m'lik kısa rotalar gerçekten yürünür.
- **Mayın aşaması atlanmaz**: erken alarm, mayın kurulmadan pusuya geçirmez. `PlantMines` içinde alarm çalınsa da üç mayın kurulabilir, siper fazı ve pusu normal akar; alarm altında pusu kazanılabilir.
- **Zamanlama / kaçış**: üç mayın kurulmadan öncü araç pusu çıkış işaretini (x=51) geçerse görev `Öncü araç mayın hattını geçti!` ile biter. Patlatılan araçlar yok edilemezse spline sonuna ulaşan araç için `… kaçış noktasına ulaştı!` sonucu gelir. Eski "pusu açığa çıktı, 5 saniye içinde sipere dön" zaman aşımı kaldırılmıştır.
- **Aynı karede sonuç önceliği** (`MissionManager.LateUpdate`): ölüm → hedef kaçışı → bekleyen görev hatası → görev tamamlanması (+75 altın). Aynı karede ölüm ve tamamlanma olursa ölüm kazanır.

## Ana akış

1. Açılış telsizi bitene kadar hareket ve silah girdisi kilitli olmalı. Sonra kuru dere yatağından gözlem siperine ilerle. Hedef oku ve çevre işaretleri yolu buldurmalı.
2. Gözlem siperinde kamera kuzey yolundaki konvoya yönelmeli; görüşte duvar olmamalı. Kontrol geri geldiğinde konvoya bakarak gözlemi tamamlayabilmelisin.
3. Konvoy mayın aşamasına girince kuzey yolunda ilerlemeye başlar. 1, 2 ve 3 numaralı işaretlere sırayla yaklaş; her birinde tek etkileşimle mayın tam işarete kurulmalı. Projektör ışığı hattı tararken ışık altında 1.4 s'den uzun kalma; gerektiğinde güneydeki sipere çekil. Üçüncü mayından siperin doğu ucundaki giriş işaretini izleyerek patlatma mevzisine yürüyebilmelisin; patlatma kilidi bu aşamada açılır.
4. Üç araç işaretlerle hizalandığında tek patlatma girdisi üçünü de durdurmalı. Erken veya geç patlatmada kaçan araç anlaşılır biçimde fark edilmeli ve görev tutarlı sonuçlanmalı.
5. Doğu sığınağındaki ilk iki asker siper arkasından çıkmalı; gözünün önünde belirmemeli. İkisini durdur; karşı saldırıdan sonra doğrudan tahliye hattına yönelirsin. Tahliye hattındaki ikinci devriye de görüş perdesi arkasından çıkar. Zorunlu bir kapı/ara geçiş yoktur; nöbetçiler yaşıyorken kapıya ulaşmak görevi tamamlamaz, ikisini de durdurduktan sonra tahliye bölgesine ulaşman yeterlidir.
6. Kapıya ulaşınca HUD kapanmalı, sonuç ekranı açılmalı ve yeniden başlatma/bölüm geçişi çalışmalı.

## Yanlış karar ve hata denemeleri

- **Örtü arkasında bekle**: konvoy ve askerler duvar arkasındaki oyuncuyu görmez; metre dolmaz, alarm çalmaz.
- **Gözlemden önce düz yola çık**: alarm anında çalar, konvoy 1.45× hızla hareket eder, karşı saldırı askerleri uyanır; açıkta kalırsan konvoy ateşiyle ölebilirsin.
- **Gözlemden önce konvoya ateş et / hasar ver**: erken alarm çalar; `PlantMines` aşaması atlanmaz, konvoy hızlanır, mevcut askerler alarma geçer. Yine de üç mayını kurup pusuyu kazanabilmelisin.
- **Mayın kurarken projektör ışığına yakalan**: 1.4 s sonra alarm çalar; aynı kurallar işler (hız, karşı ateş, asker uyarımı), mayın aşaması sürer.
- **Mayın kurarken virajdan gelen araca açıkta yakalan**: konvoy ateş açar; mayın hattına körlemesine girmez, hızlanır.
- **Hiç mayın kurma veya üçüncü mayına çok geç kal**: öncü araç çıkış işaretini geçince görev `Failed` olur.
- **Pusu patlatmasını siper fazında erken vermeyi dene**: patlatma bu aşamada kilitlidir; ışık/konvoy görüşüyle alarm çalar ve siper fazı sürer.
- **Mayınları kurduktan sonra hiç patlatma / erken veya geç patlat**: kalan araç kaçış noktasına ulaşınca görev hatası oluşur; kalan hedeflerle çelişkili ikinci bir sonuç gelmez.
- **Erken alarm altında tam koşu**: üç mayın kurulur, konvoy hizalanınca tek patlatma üç aracı da durdurur; uyanan iki karşı saldırı askeri etkisiz hale getirilir, tahliye nöbetçileri temizlenir ve serbest rotayla kapıya varılır; görev `Completed` olur.
- **Görev sırasında öl**: tek başarısızlık sonucu gösterilmeli; yeniden başlatma bölüm başından tutarlı başlamalı.
- **Harita kenarından düş**: görev başarısız olmalı.

## Ölçü ve bildir

- Toplam süre; hedef 5-10 dakika. Hızlı otomatik test bu süreyi temsil etmiyor.
- Yolunu kaybettiğin yer, göremediğin hedef veya anlaşılmayan etkileşim.
- Alarm öncesi şüphe uyarısı ve projektör ışığının okunabilirliği; konvoy hızı ve projektör algılama süresinin zorluk hissi (1.45× / 1.4 s ayarları Play Mode'da ince ayar için serileştirilmiştir).
- Görsel bütünlük, şafak ışığı/fog, siperlerin okunabilirliği, telsiz sesinin anlaşılabilirliği ve mobil ekrandaki HUD.
- Orta sınıf Android cihazda 30 FPS (kule projektörü gölgesiz tek spot ışığıdır; cihaz profili hâlâ ölçülmelidir).

## Otomasyonun sınırı

Editör test sürücüsü yaklaşma, mayın hattı, karşı saldırı ve tahliyede gerçek hareket girdisi kullanır; `TryFirePublic()` ile piyade nişanı/ateşi doğrudan yönetilir. 21 Aralık 2026 Play Mode testleri (NUnit, `Phase2PlayModeTests`):

- `Level01_ConvoyMovesOnSpline_MinePlantAndDetonate_CompletesMission` — açılışta konvoyun beklemesi, gözlem sonrası spline hareketi, gerçek ateş girdisiyle üç mayın, patlatma kilidi, hizalanınca tek patlatma, karşı saldırı/tahliye ve tamamlanma: **geçti**.
- `Level01_EarlyAlarm_DoesNotSkipMinePhase_AndAmbushStillWins` — erken hasarla alarm; faz 3'te kalma, 1.45× hız, mevcut 2 askerin uyanıp alarma geçmesi, yeni asker doğmaması, tahliye nöbetçilerinin pasif devriyede kalması, gizlilik HUD'ının `ConvoyEncounterController` tarafından gösterilmesi; ardından **gerçek hareket girdisiyle** gözlemden mayın hattına yürüme, üç mayını gerçek ateş girdisiyle kurma, sipere yürüme, uyanan karşı saldırı askerlerini gerçek AK-74 ateşiyle durdurma, hizalanınca gerçek patlatma girdisi, doğu yaklaşımını yürüme, nöbetçileri gerçek silahla temizleme ve serbest rotayla kapıya varıp tamamlanma: **geçti**.
- `Level01_BehindCover_ConvoyCannotSpotPlayer_ThenOpenSightRaisesAlarm` — siper arkasında 1.8 s boyunca algı 0; açık görüşte önce şüphe uyarısı (alarm değil), sonra alarm: **geçti**.
- `Level01_FreeExtraction_NeedsLivingGuards_AnyReasonableRouteCompletes` — `ExitLane_SouthOfBunker` yok; nöbetçiler yaşıyorken kapıya varış tamamlamıyor; nöbetçiler temizlenince kuzeydoğu rotasından varış `Completed`: **geçti**.
- `Level01_ExhaustingMines_WithSurvivingVehicles_FailsAfterDelay` — erken boşa patlatma sonrası gecikmeli kaynak tükenmesi hatası: **geçti**.
- `Level01_TowerSearchlight_SweepsMineLane_AndRaisesAlarmOnlyInTheBeam` — projektörün salınımı, siperin koni dışında kalması, mayın hattında ışık altında alarm ve mayın fazının korunması: **geçti**.
- `Level01_ResidentSoldiers_PatrolVisibleDuringMinePhase_WithoutRaisingAlarm` — mayın fazında dört askerin de pasif devriyede gerçekten konum değiştirdiği (3.2 s'de > 0.6 m), rota sayısı, pasif/uyarılmamış kalma ve alarm çalmaması: **geçti**.
- `Level01_SoldierSight_RaisesSharedAlarm_AndKeepsMinePhase` — konvoy ve projektör menzili dışında, yalnızca uyanan askerin gördüğü oyuncunun ortak alarmı açması, konvoyun hızlanması, iki karşı saldırı askerinin alarma geçmesi ve mayın fazının korunması: **geçti**.

Normal tam koşu, örtü, kaynak tükenmesi, serbest tahliye ve projektör testleri yaklaşma/gözlem aşamasında konum taşıma ve hasar kısayolu kullanır; erken alarm testi ise faz 3'ten itibaren tamamen gerçek hareket/ateş/patlatma girdisiyle yürür (yalnızca erken saldırı tetikleyicisi hasar çağrısıdır). Serbest insan oynayışı, dokunmatik kontroller, hedef süre ve Android cihazda 30 FPS hâlâ gerçek oyuncu/cihaz testini gerektirir.

## Kapsam dışı görsel cila

Karakter/araç sanatı yenileme, yeni VFX, ses miksajı, menü/portre görselleri, gelişmiş gölge-ışık ayarları ve Android cihaz profili çıkarımı bu düzeltmenin kapsamı dışındadır.
