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

Editör test sürücüsü yaklaşma, mayın hattı ve tahliyede gerçek hareket girdisi kullanıyor. Mayın kurmayı doğrudan `TryPlantMine()` ile, piyade nişanını doğrudan `TryFirePublic()` ile tetikliyor; ilk çatışmada oyuncuyu mevziye taşıyor. Bu yüzden dokunmatik etkileşim, serbest nişan, gerçek zorluk ve yön bulma yalnız bu testlerle onaylanmış sayılmaz.
