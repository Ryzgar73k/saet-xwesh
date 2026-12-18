# Bölüm 1 · Mayın Pusu — oynanış kabul testi

Bu liste, Editör otomasyonunun ölçemediği oyuncu deneyimini doğrulamak içindir. Unity Play Mode'a `Level01_MineAmbush` sahnesinden gir; bölüm başından yeniden başlayarak dene. Toplam gerçek süreyi ve takıldığın aşamayı kaydet.

## Ana akış

1. Açılış telsizi bitene kadar hareket ve silah girdisi kilitli olmalı. Sonra kuru dere yatağından gözlem siperine ilerle. Hedef oku ve çevre işaretleri yolu buldurmalı.
2. Gözlem siperinde kamera konvoya yönelmeli. Kontrol geri geldiğinde konvoya bakarak gözlemi tamamlayabilmelisin.
3. Yol üzerindeki 1, 2 ve 3 numaralı işaretlere sırayla yaklaş; her birinde tek etkileşimle mayın tam işarete kurulmalı. Üçüncü mayından güneydeki patlatma mevzisine çarpışmadan yürüyebilmelisin.
4. Üç araç işaretlerle hizalandığında tek patlatma girdisi üçünü de durdurmalı. Erken veya geç patlatmada kaçan araç anlaşılır biçimde fark edilmeli ve görev tutarlı sonuçlanmalı.
5. Doğu sığınağındaki ilk iki askeri durdur; güney patikadan ilerle. Tahliye hattındaki ikinci devriye uyarıldıktan sonra etkinleşmeli. Devriye temizlenmeden kapıya koşmak görevi tamamlamamalı.
6. Kapıya ulaşınca HUD kapanmalı, sonuç ekranı açılmalı ve yeniden başlatma/bölüm geçişi çalışmalı.

## Yanlış karar ve hata denemeleri

- Gözlemden önce düz yola çık: konvoy harekete geçmeli, görünür tehdit uyarısı gelmeli; açıkta kalırsan ateşle ölebilmelisin.
- Gözlemden önce konvoya ateş et: erken saldırı normal pusu aşamasını atlatıp tutarlı bir çatışma durumuna geçmeli.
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
