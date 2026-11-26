# Mola Hatırlatıcı

Bilgisayar başında uzun süre çalışırken belirli aralıklarla mola vermeyi ve gözleri dinlendirmeyi hatırlatan küçük bir Windows uygulaması. Görev çubuğunun sağındaki simge alanında çalışır.

**[MolaHatirlatici.exe'yi indir](https://github.com/uslumehmet/MolaHatirlatici/releases/latest/download/MolaHatirlatici.exe)** · Windows 10 / 11 · Kurulum gerekmez

![Ayarlar](docs/ayarlar.png)

![Bildirim](docs/bildirim.png)

## Neler yapabiliyor?

- **Her X dakikada bir**, **her gün belirli bir saatte** ya da **yalnızca bir kez** hatırlatma
- İstediğiniz kadar hatırlatma ekleyebilir, mesajlarını kendiniz yazabilirsiniz
- Hatırlatma sağ altta bildirim olarak, ekranın ortasında pencere olarak ya da ikisi birden gösterilebilir
- **Ertele** ve **Atla** düğmeleri
- Windows bildirim sesi, kendi seçtiğiniz ses dosyası (.wav, .mp3) ya da sessiz
- Uyku veya kilit ekranından dönünce sayaçlar sıfırdan başlar (kapatılabilir)
- Simgeye sağ tıklayarak hatırlatmaları duraklatma
- Türkçe ve İngilizce arayüz
- Windows açılışında simge alanında kendiliğinden başlar

Varsayılan olarak 20-20-20 kuralına göre ayarlıdır: her 20 dakikada bir, 20 saniye boyunca uzağa (yaklaşık 6 metre) bakmanızı hatırlatır.

## Göz molası neden işe yarar?

Ekrana uzun süre bakarken göz yakına odaklanmak için sürekli çalışır ve normalden çok daha az göz kırparız. Gözde yanma, kuruluk, bulanık görme ve baş ağrısı buradan kaynaklanır ("dijital göz yorgunluğu"). Kısa aralarla uzağa bakmak bu şikâyetleri hafifletir. Bu şikâyetler geçicidir ve ekran gözlere kalıcı zarar vermez. Mola vermek yorgunluğu azaltır ama gözle ilgili bir sorunun tedavisi yerine geçmez.

## Kullanım

Exe'yi indirip çift tıklamanız yeterli. Açılan pencerede hatırlatmalarınızı düzenleyip **Kaydet**'e basın. Pencereyi kapattığınızda uygulama simge alanında çalışmaya devam eder. Ayarları açmak için göz simgesine tıklayın, tamamen kapatmak için sağ tıklayıp **Çıkış**'ı seçin.

İlk açılışta Windows "Windows bilgisayarınızı korudu" uyarısı gösterebilir. Uygulama imzalı olmadığı için çıkan bu uyarıyı **Ek bilgi → Yine de çalıştır** ile geçebilirsiniz.

## Geliştirme

C# ve .NET 10 (WinForms) ile yazıldı. Kodu derlemek için [.NET 10 SDK](https://dotnet.microsoft.com/download) gerekir. Uygulamayı kullanmak için gerekmez.

```
dotnet run --project src/MolaHatirlatici
dotnet test
```

- `src/MolaHatirlatici`: simge alanı, bildirim ve ayarlar penceresi
- `src/MolaHatirlatici.Core`: zamanlama mantığı ve ayarlar
- `tests`: birim testleri

## English

A small Windows tray app that reminds you to take breaks and rest your eyes. Add reminders that repeat every X minutes, fire daily at a set time or only once, and write your own messages. Reminders can appear as a notification in the bottom-right corner, as a window in the center of the screen, or both, with **Snooze** and **Skip** buttons. You can use the Windows notification sound, your own .wav/.mp3 file or no sound. Switch the language from the tray menu (**Dil / Language**) or in the settings. [Download MolaHatirlatici.exe](https://github.com/uslumehmet/MolaHatirlatici/releases/latest/download/MolaHatirlatici.exe), no installation needed.

## Lisans

[MIT](LICENSE)
