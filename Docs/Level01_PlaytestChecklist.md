# Bölüm 1 · Mayın Pusu — oynanış kabul testi

Bu liste, Editör otomasyonunun ölçemediği oyuncu deneyimini doğrulamak içindir. Unity Play Mode'a `Level01_MineAmbush` sahnesinden gir; bölüm başından yeniden başlayarak dene. Toplam gerçek süreyi ve takıldığın aşamayı kaydet.

## Ana akış

1. Açılış telsizi bitene kadar hareket ve silah girdisi kilitli olmalı. Sonra kuru dere yatağından gözlem siperine ilerle. Hedef oku ve çevre işaretleri yolu buldurmalı.
2. Gözlem siperinde kamera kuzey yolundaki konvoya yönelmeli; görüşte duvar olmamalı. Kontrol geri geldiğinde konvoya bakarak gözlemi tamamlayabilmelisin.
3. Konvoy kuzey yolunda ilerlerken 1, 2 ve 3 numaralı işaretlere sırayla yaklaş; her birinde tek etkileşimle mayın tam işarete kurulmalı. Kurarken konvoyla karşılıklı görüş olmamalı. Üçüncü mayından siperin doğu ucundaki giriş işaretini izleyerek patlatma mevzisine yürüyebilmelisin.
4. Üç araç işaretlerle hizalandığında tek patlatma girdisi üçünü de durdurmalı. Erken veya geç patlatmada kaçan araç anlaşılır biçimde fark edilmeli ve görev tutarlı sonuçlanmalı.
5. Doğu sığınağındaki ilk iki asker siper arkasından çıkmalı; gözünün önünde belirmemeli. İkisini durdurup güney patikadan ilerle. Tahliye hattındaki ikinci devriye de görüş perdesi arkasında başlamalı. İşareti izleyip perdenin güneyinden dolan; devriye temizlenmeden kapıya koşmak görevi tamamlamamalı.
6. Kapıya ulaşınca HUD kapanmalı, sonuç ekranı açılmalı ve yeniden başlatma/bölüm geçişi çalışmalı.

## Yanlış karar ve hata denemeleri

- Gözlemden önce düz yola çık: konvoy harekete geçmeli, görünür tehdit uyarısı gelmeli; açıkta kalırsan ateşle ölebilmelisin.
- Gözlemden önce konvoya ateş et: erken saldırı normal pusu aşamasını atlatıp tutarlı bir çatışma durumuna geçmeli.
- Mayın kurarken virajdan gelen araca açıkta yakalan: konvoy ateş açıp durmalı; mayın hattına körlemesine girmemeli.
- Hiç mayın kurma veya üçüncü mayından sonra sipere geç kal: öncü araç hattı geçince görev başarısız olmalı.
- Mayınları kurduktan sonra hiç patlatma: araç kaçışı görev hatasına dönüşmeli.
- Bir aracı kaçıracak kadar erken/geç patlat: kalan hedefler ve hata sonucu çelişmemeli.
- Görev sırasında öl: tek başarısızlık sonucu gösterilmeli; yeniden başlatma bölüm başından tutarlı başlamalı.
- Harita kenarından düş: görev başarısız olmalı.

## Ölç ve bildir

- Toplam süre; hedef 5–10 dakika. Hızlı otomatik test bu süreyi temsil etmiyor.
- Yolunu kaybettiğin yer, göremediğin hedef veya anlaşılmayan etkileşim.
- Konvoyun görüş alanı, mayın zamanlaması, iki çatışmanın zorluğu ve tahliye bitişi.
- Görsel bütünlük, siperlerin okunabilirliği, telsiz sesinin anlaşılabilirliği ve mobil ekrandaki HUD.

## Otomasyonun sınırı

Editör test sürücüsü yaklaşma, mayın hattı, karşı saldırı ve tahliyede gerçek hareket girdisi kullanıyor. Üç mayını ateş girdisiyle kuruyor ve patlatmayı kumanda girdisiyle yapıyor. Piyade nişanı ve ateşi doğrudan `TryFirePublic()` ile yönetiliyor. Bu yüzden dokunmatik etkileşim, serbest nişan, gerçek zorluk ve yön bulma yalnız bu testlerle onaylanmış sayılmaz.

## 19 Aralık otomasyon kaydı

- Açılış kilidi sonrası gözleme gerçek hareketle varış ve duvarsız görüş hattından bakış tutma: geçti.
- Üç mayını kurma, siperin doğu girişinden mevziye yürüme, üç aracı tek komutla patlatma: geçti; oyuncu 100 canla siperde kaldı.
- İlk iki askerin NavMesh üzerinde ve başlangıçta siper arkasında olması: doğrulandı. Test sürücüsünün AK-74 çatışması geçti.
- Tahliye askerlerinin yaklaşmada gizli, güney rota sonunda görünür olması ve tahliyeye gerçek yürüyüş: geçti; görev `Completed` oldu.
- Gözlemden önce yol ihlali: konvoy çatışması aşamasına geçti. Play Mode sonunda Unity konsolunda 0 hata vardı.
- Oyuncunun serbest oynayışı, dokunmatik kontroller, hedef süre ve orta sınıf Android'de 30 FPS henüz doğrulanmadı.
- Sahneye bağlı viraj ve pusu çıkışı işaretleriyle Play Mode denemesi: hazırlık aşamasında konvoy hareket ederken viraj uyarısı tetiklendi; mayın kurmadan öncü araç çıkış işaretini geçince görev `Failed` oldu. Testten sonra Play Mode kapatıldı; konsolda 0 hata vardı.
- Karşı saldırı ve tahliye askerleri artık sahnede baştan mevcut. Play Mode açılışında dört AI bekliyordu; oyuncu tahliye bölgesine aşama başlamadan yaklaşınca iki nöbetçi uyandı, karşı saldırı aşaması açılınca ilk iki asker uyandı. Görünür doğma yerine erken rota ihlali de tepki veriyor; oyuncunun doğal oynayışında zamanlama ve çatışma hissi hâlâ test edilmeli.
- Asker grubu değişikliğinden sonra aşama 3'ten başlatılan zamanlı pusu testinde üç araç tek patlatmayla yenildi. Ayrı Play Mode oturumunda aşama 6'dan başlatılan AK-74 çatışması iki askeri yendi; gerçek girdili tahliye rotası 13,3 saniyede `Completed` oldu. Bu iki oturum, bölüm başından sona kesintisiz insan oynayışının yerine geçmez; son konsol kontrolü 0 hataydı.

## Son otomasyon doğrulaması

- Tek Play Mode oturumunda başlangıçtan gözleme yüründü, üç mayın gerçek ateş girdisiyle kuruldu, sipere yüründü ve üç araç tek kumanda girdisiyle durduruldu. Karşı saldırı ve tahliyeye ışınlanmadan yüründü; dört asker yenildi ve görev `Completed` oldu. Play Mode kapatıldı, Unity konsolunda 0 hata vardı.
- Ayrı erken patlatma denemesinde araçlar mayın hattının önündeyken kumanda girdisi verildi. Üç mayın tükendi, üç araç sağlam kaldı ve görev `Failed` oldu. Bu denemede test sürücüsünün kendi `AmbushReport` alanı `RUNNING` kaldı; oyun sonucu `MissionManager.State` üzerinden doğrulandı.
- Gözlem sonrasında uzun süre açıkta bekleme denemesinde konvoy oyuncuyu vurdu ve görev `Failed` oldu.
- Serbest insan oynayışı, dokunmatik kontroller, hedef süre ve Android cihazda 30 FPS hâlâ oyuncu testini gerektiriyor.
