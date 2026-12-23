# Bölüm 1 · Mayın Pusu — oynanış kabul testi

Bu liste, Editör otomasyonunun ölçemediği oyuncu deneyimini doğrulamak içindir. Unity Play Mode'a `Level01_MineAmbush` sahnesinden gir; bölüm başından yeniden başlayarak dene. Toplam gerçek süreyi ve takıldığın aşamayı kaydet. Kuş bakışı şema: `Docs/Level01_Layout.svg` (kuzey = Z+, şemada aşağı).

## Kuş bakışı rota özeti

- **Başlangıç** (-145,-70) → kuru dere yatağı → **ara nokta** (-95,-42) → **gözlem siperi** (-47,6).
- **Mayın hattı**: gözlemden güneydeki güvenli patika üzerinden 1 (0,18), 2 (20,18), 3 (40,18) işaretli noktaları → **patlatma siperi** (24,-1.5). Ölçülen güvenli yürüyüş koridoru z=14.5 (kurma duraklarında siteye yatay ≤1.5 m; site yarıçapı 4 m).
- **Karşı saldırı**: mevcut doğu askerleri `Counterattack_1` (84,-14)↔(87,-10) ve `Counterattack_2` (80,-18)↔(80,-15) devriyelerinde; görev başından gerçek algılamayla aktiftir, faz 0–5 rotasını görmez. Aşama 6'da (konvoy durdurulduktan sonra) hedef olurlar; alarm olursa aynı anda sahada koşarak karşılık verirler.
- **Tahliye**: nöbetçiler (106,-26) ve (114,-35) (devriyeler (104,-25)↔(110,-24) ve (111,-33)↔(119,-38)), **tahliye bölgesi** doğu kapısı (124,-46). Zorunlu ara geçiş yoktur; nöbetçiler hayattayken varış görevi tamamlamaz, nöbetçiler temizlendikten sonra kuzeydoğudan, güneyden ya da batı patikasından gelmen yeterlidir.
- **Kule A** `Observation_RelayTower` (-57,-2), çelik direkli projektör pivotu (`Tower_SearchlightMast_A`) kulenin 13.35 m üstünde: 90 m menzil, **10.2° spot açısı (iç 4.5°)**, 4.5°/s dönüş, uç noktalarda 2.0 s bekleme, faz 0. Tarama hedefleri (Inspector'da `scanTargets`): (-38,18) → (0,18) → (20,18); batı mayın hattını ve yaklaşma koridorunu tarar (10.2° ile Site 2'de beklerken Site 1'e taşmaz).
- **Kule B** `KillZone_Watchtower` `Tower_003.prefab` (70,10) (beton kaideli gözetleme kulesi, pivot 13.35 m): 40 m menzil, 11° spot açısı (iç 4.5°), 8°/s dönüş, uçlarda 2.4 s bekleme, **faz 8.7 s**. Tarama hedefleri (40,18) → (40,3.5); yalnız doğu mayın noktasını ve siper girişini tarar, diğer her yer menzil dışıdır.
- **Görünen huzbe + zemin havuzu**: her kulede `Tower_SearchlightBeam_*` (aynı menzil/açıda koni mesh'i, `SearchlightBeam.shader`: `Cull Back`, Early-Z dostu, sis sönümlemeli, sahne derinliğiyle kesilir, `ZWrite Off`, additive, gölgesiz) ve çelik direk + metal kasa içinde lens; gerçek spot ışık `Hard` gölge düşürür (`Mobile_RPAsset`: `ShadowDistance=80`, `AdditionalLightsShadowmapResolution=1024`; `PC_RPAsset`: `ShadowDistance=95`). Huzbe, havuz ve algılama aynı forward/açı/menzil verisini kullanır.
- **Patlatma siperi**: `Ambush_SouthShelter` (x=-14..12.5, 2.8 m tam boy) batı tarafında tam gizleme sağlar; `Ambush_DetonationParapet` (x=12.5..34, **1.68 m üst yükseklik**) `Cover (24,-1.5)` önünde çömelince tam koruma, ayakta tüm üç Hummer tavanını ve yaklaşma hizasını görüş hattı verir.
- **Gerçek algılı dört asker**: dört mevcut asker de görev başından aktiftir; 40 m algılama, 150° koni, 9 m yakınlık, LOS ile oyuncuyu görür. `DormantEnemyGroup` her gruba `alarmGroupId` atar; yerel alarm (`TriggerLocalizedAlarm`) yalnızca aynı gruptaki askerlere yayılır, karşı saldırıdan tahliye nöbetçilerine asla sızmaz.

## Telsiz ses eşleştirmesi

| Aşama | Klip | Konuşma (özet) |
| --- | --- | --- |
| Açılış / yaklaşma | `level01_approach.wav` | Konvoy yaklaşmadan sol patikadan gözlem noktasına ilerle. |
| Gözlem noktasına varış | *(kaldırıldı)* | Prematüre `"Gözlem siperine ulaştın"` sesi kaldırıldı; yaklaşma `level01_approach.wav`, gözlem `level01_observe.wav` ile temiz akar. |
| Gözlem | `level01_observe.wav` | Komuta: Kule ışıklarını izle. Boşlukta üç mayını kur. (4.36 s klip, `Observation_SweepFocus` `(10, 1.5, 16)` hedefine bakar.) |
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
- **Tek şüphe metresi**: `Detection01` (eski ayrı `_searchlightExposure` kaldırıldı). GİZLİ → ŞÜPHELİ → ALARM. Dolum hızı `max(araç 1/1.4 s, kule 1/1.4 s)` (aynı anda gören kaynaklar toplanmaz, en hızlısı geçerli); kesintide saniyede **0.45** azalır. HUD etiketi `GİZLİ / GİZLİ (ŞÜPHE) / ŞÜPHELİ / ALARMDA`.
- **Konvoy görüşü**: hazırlıkta 26 m, alarm/çatışmada 32 m, 120° görüş konisi, 3.5 m yakın fark etme. Görüş hattı fiziksel engellerle (siper, sığınak, sırt) kesilir; duvar arkasından görülme olmaz.
- **Kule projektörleri**: A 90 m/12° ve B 40 m/11° dar spot; yukarıdaki hedefler arasında deterministik alt adımlı tarama (`TowerSearchlight.Advance`; `Time.deltaTime` hedefe varışta kalan süreyi taşır, uçlarda dwell, `startPhaseSeconds` ön-ilerletme, `MotionTime` test/gözlem için açık). **Çok örnekli algılama**: ayak 0.12, merkez 0.9, baş 1.68, omuzlar ±0.27@1.35 (CC yüksekliğine göre ölçekli); beş noktadan biri koni içinde ve ışıktan net LOS'taysa algılanır. Işık altında kesintisiz ~1.4 s alarmı açar; kısa temas yalnız uyarı/metre doldurur (21 Aralık Play Mode testleriyle ölçüldü). Duvar arkasında ışın ilk engelde kesildiği için algı ve havuz sızmaz.
- **Alarm sonrası odak**: alarm anında yalnız o anda oyuncuyu gerçekten gören kule(ler) `FocusOnLastSeen(playerPos, 4f)` ile son görülen noktaya döner ve ~4 s orada kalır (kule arkasından takip yok); süre bitince sabit tarama düzenine döner. Görmeyen kule etkilenmez.
- **Asker görüşü**: dört asker de baştan gerçek algılamayla çalışır (`detectionRange=40`, `fieldOfView=150`, `proximityAlertRadius=9`, LOS). Oyuncuyu ilk kez gören asker `OnPlayerSpotted` yayar; `ConvoyEncounterController` bunu ortak alarm olarak işler (konvoy 1.45× hızlanır, mevcut 4 askerden `RespondsToAlarm` grubu `TriggerAlert` ile uyarılır, telsiz/HUD `ALARMDA` olur, `PlantMines` atlanmaz). Yeni asker doğmaz.
- **Yerel alarm çapraz etkisi**: `DormantEnemyGroup.RaiseAlarm` artık `TriggerLocalizedAlarm` (18 m yerel yayılım) değil `TriggerAlert` (yayılımsız komut) kullanır; böylece karşı saldırı grubundan (~(84,-14)) tahliye grubuna (~18 m) alarm sızmaz. `RespondsToAlarm=false` olan `L01_ExtractionInfantry` ortak alarma katılmaz. Askerin kendi gördüğü oyuncu için `TriggerLocalizedAlarm` yalnız kendi görüşüyle (LOS) tetiklenir; aynı ekipteki diğer askeri gecikmeli uyarır.
- **Erken saldırı**: konvoya **gerçek AK-74 ateşi** (`TryFirePublic`, 30 mermi zırh çarpanı 0 → hasar vermeden `OnAttacked`) alarmı anında açar; gözlemi bitirmeden yola çıkmak alarm açmaz, `"GÖZLEM TAMAMLANMADI · SİPERE DÖN"` uyarısı verir (görünürlük ve projektör algılaması ayrıca işler). Faz 0–2'de alarm çalarsa mayın kurma kilidi hemen açılır (`AdvanceToPlantMinesOnAlarm`). Pusu çözüldükten sonra (Faz 6–8 veya tüm araçlar yokken) sahte konvoy/erken saldırı alarmı asla çalmaz. Konvoyun seyir hızı **1.45×** olur, vitesi beklemeden kalkar; görüş hattındaki araç 1.5 s maruz kalınca 22 hasar / 0.85 s aralıkla karşı ateş eder. Çömelme konvoya görünmezlik vermez (3 yükseklik örneği). Araç kaynaklı ölümde sonuç nedeni `KONVOY TARAFINDAN VURULDUN` olur.
- **Görünür asker uyarımı**: alarm anında mevcut karşı saldırı askerleri (2) `TriggerAlert` ile `ALARMDA` durumuna geçer ve oyuncuya doğru ilerler; yeni asker doğmaz. Tahliye nöbetçileri alarmdan etkilenmez; gerçek algılamayla nöbet tutar, kendi aşamaları gelince (`Awaken`) hedef olur. Devriye ajanlarının durma mesafesi 0.6 m'ye çekildiği için 3-6 m'lik kısa rotalar gerçekten yürünür.
- **Sessiz pusu sonrası karşı saldırı**: konvoy fark edilmeden yok edilirse karşı saldırı aşaması iki doğu askerini oyuncunun son konumuna yöneltir. Normal görev Play Mode testinde askerin alarm durumuna geçip devriye noktasından en az 0,5 m ayrıldığı doğrulandı; tahliye nöbetçileri kendi aşamalarına kadar devriyede kalır.
- **Mayın aşaması atlanmaz**: erken alarm, mayın kurulmadan pusuya geçirmez. `PlantMines` içinde alarm çalınsa da üç mayın kurulabilir, siper fazı ve pusu normal akar; alarm altında pusu kazanılabilir.
- **Zamanlama / kaçış**: üç mayın kurulmadan öncü araç pusu çıkış işaretini (x=51) geçerse görev `Öncü araç mayın hattını geçti!` ile biter. Patlatılan araçlar yok edilemezse spline sonuna ulaşan araç için `… kaçış noktasına ulaştı!` sonucu gelir. Eski "pusu açığa çıktı, 5 saniye içinde sipere dön" zaman aşımı kaldırılmıştır.
- **Aynı karede sonuç önceliği** (`MissionManager.LateUpdate`): ölüm → hedef kaçışı → bekleyen görev hatası → görev tamamlanması (+75 altın). Aynı karede ölüm ve tamamlanma olursa ölüm kazanır.

## Ana akış

1. Açılış telsizi bitene kadar hareket ve silah girdisi kilitli olmalı. Sonra kuru dere yatağından gözlem siperine ilerle. Hedef oku ve çevre işaretleri yolu buldurmalı.
2. Gözlem siperinde kamera kule A'nın tepesindeki ışığa yönelmeli (2.2 s odak); görüşte duvar olmamalı. Kontrol geri geldiğinde kule ışığına bakarak gözlemi tamamlayabilmelisin; bu sırada iki kulenin tarama düzenini izleyebilirsin.
3. Konvoy mayın aşamasına girince kuzey yolunda ilerlemeye başlar. 1, 2 ve 3 numaralı işaretlere sırayla yaklaş; her birinde tek etkileşimle mayın tam işarete kurulmalı. Ölçülen sıfır-ışık çıkış pencereleri (`z=14.5` rota, gerçek girdiyle 16.91 s): **9.0–10.6 s, 31.2–32.8 s, 86.6–88.2 s, 108.8–110.4 s** (B `dwell=2.4, ph=8.7`). İlk pencereden 9.3–9.9 s civarı çıkıp z=14.5 hattında ilerlemek üç mayını da alarmsız kurar (ölçüm: çıkış 10.05 s, bitiş 26.95 s, maks. şüphe 0.000). Metre toleranslı oynayışta güvenli çıkış aralıkları 6.65–11.10, 14.00–15.10, 25.95–33.25 s. Gözlem, siper ve tahliye hiç aydınlanmaz. Işık altında 1.4 s'den uzun kalma; şüphe dolarsa güneydeki sipere çekil (0.45/s azalır). Üçüncü mayından siperin doğu ucundaki giriş işaretini izleyerek patlatma mevzisine yürüyebilmelisin; patlatma kilidi bu aşamada açılır.
4. Üç araç işaretlerle hizalandığında tek patlatma girdisi üçünü de durdurmalı. Erken veya geç patlatmada kaçan araç anlaşılır biçimde fark edilmeli ve görev tutarlı sonuçlanmalı.
5. Doğudaki iki karşı saldırı askeri baştan beri (84,-14)↔(87,-10) ve (80,-18)↔(80,-15) hattında nöbet tutar; konvoy durdurulunca aşama hedefi olurlar ve oyuncunun bulunduğu yöne ilerler. İkisini durdur; karşı saldırıdan sonra doğrudan tahliye hattına yönelirsin. Tahliye hattındaki ikinci devriye de görüş perdesi arkasından çıkar. Zorunlu bir kapı/ara geçiş yoktur; nöbetçiler yaşıyorken kapıya ulaşmak görevi tamamlamaz, ikisini de durdurduktan sonra tahliye bölgesine ulaşman yeterlidir.
6. Kapıya ulaşınca HUD kapanmalı, sonuç ekranı açılmalı ve yeniden başlatma/bölüm geçişi çalışmalı.

## Yanlış karar ve hata denemeleri

- **Örtü arkasında bekle**: konvoy, iki kule ve dört asker duvar arkasındaki oyuncuyu görmez; ışın, huzbe ve havuz duvarda kesilir; metre dolmaz, alarm çalmaz.
- **Gözlemden önce düz yola çık**: alarm açmaz; `"GÖZLEM TAMAMLANMADI · SİPERE DÖN"` uyarısı gösterilir, mayın kurma kilitli kalır. Gözlem noktasına dönünce mayın aşaması normal açılır (gerçek görüş/projektör algılaması ayrıca işler).
- **Gözlemden önce konvoya gerçek AK-74 ateşi aç**: mermi zırhı delmeden `OnAttacked` ile erken alarmı açar; `PlantMines` aşaması atlanmaz, konvoy hızlanır, mevcut askerler alarma geçer. Yine de üç mayını kurup pusuyu kazanabilmelisin.
- **Mayın kurarken kule ışığına yakalan**: kesintisiz ~1.4 s sonra alarm çalar; yalnız o an gören kule son görülen noktaya ~4 s odaklanır (sipere geçince takip etmez), aynı kurallar işler (hız, karşı ateş, asker uyarımı), mayın aşaması sürer.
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
- Alarm öncesi şüphe uyarısı ve iki kule ışığının/huzbelerinin okunabilirliği; konvoy hızı ve kule algılama süresinin zorluk hissi (1.45× / 1.4 s / B `dwell=2.4, ph=8.7` Play Mode'da ince ayar için serileştirilmiştir).
- Görsel bütünlük, şafak ışığı/fog, siperlerin okunabilirliği, telsiz sesinin anlaşılabilirliği ve mobil ekrandaki HUD. Gözlem kaydı yeni metinle eşleştirildi; doğal konuşma ve miks hâlâ insan kulağıyla değerlendirilmelidir.
- Huzbe konisi + iki gölgeli spot ışık (2048 additional shadow map, Hard) maliyeti: orta sınıf Android cihazda 30 FPS hâlâ ölçülmelidir (önceki sürüm gölgesiz tek ışıktı; `Mobile_RPAsset` `RenderScale=0.8`, `MSAA=1` korunuyor).
- Play Mode görsel kontrolünde huzbe gözlem noktasından tepedeki kaynaktan aşağı doğru güçlü ve okunur; kule B'nin konisi 40 m'de zemine geniş yayılıyor; `Ambush_SouthShelter` köşesinin arkasında koni kesiliyor. Yine de insan gözüyle farklı açılardan (özellikle yakın planda koni keskinliği/doygunluğu ve iki havuzun üst üste binmesi) son bir sanat yönü turu yapılmalı; huzbe materyaline `receive fog` uygulanmıyor ve uzak mesafede (90 m) koni belirginliği insan testiyle değerlendirilmeli.

## Otomasyonun sınırı

Editör test sürücüsü yaklaşma, mayın hattı, karşı saldırı ve tahliyede gerçek hareket girdisi kullanır; `TryFirePublic()` ile piyade nişanı/ateşi doğrudan yönetilir. 23 Aralık 2026 Play Mode testleri (`Phase2PlayModeTests` `Level01_` + `Phase4_1ControlsFixTests`): **18 `Level01_` + 3 kontrol testi = 21/21 doğrulama**.

- `Level01_AK74_FacesForward_AndCoverSeesAllMineSites` — AK-74 modelinin kameradan ileri (180° Y) baktığı ve `Cover` noktasından ayakta `Ambush_DetonationParapet` üzerinden 3 mayın noktasındaki Hummer tavanlarına net görüş hattı olduğu doğrulandı.
- `Level01_CrouchingOnOpenRoad_IsStillDetectedByConvoy` — çömelmiş oyuncunun açık yolda konvoy tarafından hâlâ algılandığı doğrulandı.
- `Level01_CleanStealthCompletion_NeverRaisesBogusAlarmInPhase6ToExtract` — gizli pusudan sonra Faz 6, 7 ve 8'de sahte konvoy/erken saldırı alarmı çalmadığı ve tahliyenin tamamlandığı doğrulandı.
- `Level01_GroupIsolation_DamagingCounterattackDoesNotAlertExtractionGuards` — karşı saldırı askerine hasar vermenin `alarmGroupId` sayesinde tahliye nöbetçilerine yerel alarm sızdırmadığı doğrulandı.
- `Level01_EarlyKilledGuards_SkipPhaseWithoutSoftlock` — önceden öldürülen piyade fazlarının 1 kare ses kesilmeden doğrudan Tahliye (8)'e geçtiği doğrulandı.
- `Level01_LeavingLookoutEarly_DoesNotCountAsAttack_AndObservationCanResume` — gözlemden önce yola çıkmanın alarm açmadığı ve gözleme dönünce mayın fazının açıldığı doğrulandı.
- `Level01_ConvoyMovesOnSpline_MinePlantAndDetonate_CompletesMission` — açılışta konvoyun beklemesi, gözlem sonrası spline hareketi, üç mayın (`PlantAllSites`), patlatma kilidi, hizalanınca tek patlatma, karşı saldırı/tahliye ve tamamlanma (not: `PlantAllSites` doğrudan `TryPlantMine()` kullanır).
- `Level01_EarlyAlarm_DoesNotSkipMinePhase_AndAmbushStillWins` — **gerçek AK-74 ateşiyle** (`TryFirePublic`, net LOS, zırh hasarsız) erken alarm; faz 3'te kalma, 1.45× hız, mevcut 2 karşı saldırı askerinin alarma geçmesi, yeni asker doğmaması, tahliye nöbetçilerinin ortak alarma katılmaması (ama aktif kalması), gizlilik HUD'ının `ConvoyEncounterController` tarafından gösterilmesi; ardından **gerçek hareket girdisiyle** z=14.5 mayın rotası (kurma duraklarında reach 1.5), üç mayını gerçek ateş girdisiyle kurma, sipere yürüme, uyanan karşı saldırı askerlerini gerçek AK-74 ateşiyle durdurma, hizalanınca gerçek patlatma girdisi, doğu yaklaşımını yürüme, nöbetçileri gerçek silahla temizleme ve serbest rotayla kapıya varıp tamamlanma: **geçti** (72.5 s).
- `Level01_BehindCover_ConvoyCannotSpotPlayer_ThenOpenSightRaisesAlarm` — siper arkasında 1.8 s boyunca algı 0 (iki kule + konvoy); açık görüşte önce şüphe uyarısı (alarm değil), sonra alarm: **geçti**.
- `Level01_FreeExtraction_NeedsLivingGuards_AnyReasonableRouteCompletes` — `ExitLane_SouthOfBunker` yok; nöbetçiler yaşıyorken kapıya varış tamamlamıyor; nöbetçiler temizlenince kuzeydoğu rotasından varış `Completed`: **geçti**.
- `Level01_ExhaustingMines_WithSurvivingVehicles_FailsAfterDelay` — erken boşa patlatma sonrası gecikmeli kaynak tükenmesi hatası: **geçti**.
- `Level01_TowerSearchlight_SweepsMineLane_AndRaisesAlarmOnlyInTheBeam` — A+B kulelerinin varlığı, 3/2 tarama hedefi, 90 m/12° vs 40 m/11°, 4.5°/8°/s, uç bekleme 2.0/2.4 s, B faz 8.7 s, spot `Hard` gölge, huzbe materyali `MobileTacticalFPS/SearchlightBeam`, huzbe mesh menzilinin spot range'e eşitliği, gölgesiz huzbe; iki kulenin de gerçekten dönmesi; siperin iki koni + konvoy dışında kalması; site 2'de (z=16.5) kesintisiz açıkta uyarı → alarm, `PlantMines` korunması, yalnız gören kule A'nın odaklanması (B değil): **geçti** (8.7 s).
- `Level01_TowerSearchlight_ShortExposure_Warns_AlarmDwell_ThenCoverDecays` — yalnız B kulesi (askerler izole): 0.2 üzeri dolum uyarısı, ~0.35 s ölçümde dolum hızı ~1/1.4 s (eşik 0.5–0.95), alarm yok; sipere geçişte 0.5 s'de azalma hızı ~0.45/s (eşik 0.30–0.60) ve tamamen sıfırlanma, alarm yok: **geçti** (1.8 s).
- `Level01_TowerSearchlight_OccludedBehindWall_DoesNotLeakOrDetect` — B kulesi 27.7 m'den `Counterattack_SpawnScreen` duvarının arkasındaki oyuncuya yöneltiliyor (açı <3°), 1.2+1.4 s boyunca algı 0 ve alarm yok: **geçti** (2.7 s).
- `Level01_TowerAlarm_FocusesOnlySeeingTower_ForAboutFourSeconds` — site 1'de yalnız A görür; alarmda A odaklanır, B odaklanmaz; oyuncu sipere geçince A son görülen noktada kalır (yeni konuma açı >8°), odak süresi 3.4–4.8 s ölçüldü (~4 s), sonrasında A tarama düzenine döner: **geçti** (12.1 s).
- `Level01_ResidentSoldiers_PatrolVisibleDuringMinePhase_WithoutRaisingAlarm` — mayın fazında 4 asker de `enabled`, 2 waypoint'li, 4 s içinde en az 0.6 m yürüdü (en uzak nokta izlenir; `Counterattack_2` kısa turda başlangıca dönebildiği için), oyuncu gerçek görüş dışındayken `IsAlerted=false`, alarm yok, algı 0: **geçti** (8.8 s).
- `Level01_SoldierSight_RaisesSharedAlarm_AndKeepsMinePhase` — konvoy (sırt arkasında) ve iki kule menzili dışındaki (54,-20) noktasında karşı saldırı askeri **~26–36 m açık görüşte** (30.6 m'ye kadar) gerçekten görüp ortak alarmı açıyor; faz 3 korunuyor, konvoy hızlanıyor, `HasAlarmedSoldiers`, iki karşı saldırı askeri alarma geçiyor, tahliye nöbetçisi **alarma geçmiyor** (çapraz yerel yayılım yok): **geçti** (4.9 s).
- `Level01_TowerSchedules_RealInputThreeMines_NoAlarm_AndMeasuredWindow` — **yeni ölçüm testi**: gözlem noktasında iki kulenin `MotionTime` farkı B fazı kadar; ölçülen sıfır-ışık penceresinin ortası (ilk uygun 9.9 / 32.0 / 87.4 / 109.6 s) beklenir; ardından z=14.5 rotası `[-26,9]→[0,14.5]→[20,14.5]→[40,14.5]→[40,3.5]→[24,-1.5]`, reach `[1.8,1.5,1.5,1.5,1.8,2.0]`, gerçek hareket + gerçek `firePressed` girdisiyle üç mayın kurulur ve sipere varılır. Ölçüm: çıkış 10.05 s, bitiş 26.95 s, **yürüyüş 16.91 s**, maks. şüphe **0.000**, alarm yok, faz 5 açıldı: **geçti** (26.9 s).

Normal tam koşu, örtü, kaynak tükenmesi, serbest tahliye, asker devriyesi ve kule testleri yaklaşma/gözlem aşamasında/erişimde konum taşıma ve hasar kısayolu kullanır; erken alarm testi erken saldırıyı da gerçek AK-74 ateşiyle tetikler ve faz 3'ten itibaren tamamen gerçek hareket/ateş/patlatma girdisiyle yürür. Kule geometri/odak/örtü testleri yalnız kuleyi ölçmek için askerleri geçici devre dışı bırakır (her test sahneyi yeniden yükler). Serbest insan oynayışı, dokunmatik kontroller, hedef süre ve Android cihazda 30 FPS hâlâ gerçek oyuncu/cihaz testini gerektirir.

## Kapsam dışı görsel cila

Karakter/araç sanatı yenileme, yeni VFX, ses miksajı, menü/portre görselleri ve Android cihaz profili çıkarımı bu düzeltmenin kapsamı dışındadır. Geçici gözlem sesinin daha sonra kullanıcı kaydıyla değiştirilmesi mümkündür.
