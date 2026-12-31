# Hollow Knight — Türkçe Yama + Native DualSense Mod

![Hollow Knight TR + Native DualSense Mod](assets/preview_intro.jpg)

![Sürüm](https://img.shields.io/badge/s%C3%BCr%C3%BCm-v1.0-blue)
![Oyun](https://img.shields.io/badge/Hollow%20Knight-v1.5.78.11833-lightgrey)
![Platform](https://img.shields.io/badge/Platform-Steam%20%26%20GOG-success)
![Kontrolcü](https://img.shields.io/badge/PS5-DualSense%20Native-purple)

**Hollow Knight (v1.5.78.11833)** için hazırlanmış **Türkçe Yama** ve **Native PS5 DualSense** (USB + Bluetooth, Titreşim, Adaptive Triggers, Dinamik Lightbar, PlayStation Tuş Simgeleri) mod paketi.

> **Hızlı İndirme:** Kurulum dosyasını ve tanıtım videosunu [Releases (v1.0)](https://github.com/Eyupegr/hollow-knight-tr-dualsense-mod/releases/latest) sayfasından indirebilirsiniz.

---

## Özellikler

### 1. Türkçe Yama (v1.5.78.11833)
- Tam Türkçe arayüz, menüler ve diyaloglar.
- Kurulum sırasında orijinal `resources.assets` dosyası otomatik olarak `.bak` yedeğine alınır.
- Paket **temizdir**: özel ana menü müziği dahil edilmemiştir; oyunun orijinal ana menü müziği çalar.

### 2. Native PS5 DualSense Desteği (USB & Bluetooth)
![Native DualSense Desteği](assets/preview_dualsense.jpg)

- **DS4Windows veya Steam Input gerekmez** — doğrudan Windows HID üzerinden çalışır (`VID 0x054C`, `PID 0x0CE6 / 0x0DF2`).
- **PlayStation tuş simgeleri:** `✕`, `○`, `□`, `△`, `L1`, `R1`, `L2`, `R2`, `Options`, `Touchpad`.
- **Yukarı-sola kayma & çift giriş düzeltmesi:** Windows/Unity'nin eski hatalı DualSense girişlerini otomatik olarak engeller.
- **Titreşim (Rumble):** Hollow Knight'ın tüm titreşim efektlerini DualSense motorlarına aktarır ve oyun içi titreşim ayarına uyar.

### Adaptive Triggers & Dinamik Lightbar

| Tetik / LED | Oyun İçi Durum | Tepki |
| :--- | :--- | :--- |
| **R2** | Dash / Shade Cloak hazır | Mekanik tıklama direnci (Shade Cloak ile daha sert) |
| **R2** | Dash bekleme süresinde | Otomatik serbest |
| **L2** | Super Dash / Crystal Heart | Şarj öncesi yay direnci, uçuşta titreşimli kristal tepkisi |
| **L2** | Focus | Hafif titreşimli nabız tepkisi |
| **Lightbar** | Normal / Soul seviyesi | Beyaz-mavi dinamik parlaklık |
| **Lightbar** | 1 Can | Kırmızı uyarı |
| **Lightbar** | Shade Dash / Super Dash | Mor / Kristal pembe |

---

## Kurulum

![Kurulum Aracı](assets/preview_installer.jpg)

1. [Releases](https://github.com/Eyupegr/hollow-knight-tr-dualsense-mod/releases/latest) sayfasından **`HollowKnight_TR_DualSense_Mod_v1.0.zip`** dosyasını indirin ve çıkartın.
2. Hollow Knight ve **DS4Windows** açıksa kapatın.
3. **`HollowKnight_TR_DualSense_Kurulum.exe`** dosyasını çalıştırın.
4. Kurulum aracı **Steam** ve **GOG** oyun klasörünü otomatik algılar (bulamazsa *Gözat...* ile seçin).
5. **Kur / Güncelle** butonuna tıklayın ve DualSense kolunuzu USB veya Bluetooth ile bağlayıp oyunu açın.

### Kaldırma (Orijinale Dönme)
- Oyunu kapatın, `HollowKnight_TR_DualSense_Kurulum.exe` dosyasını açın ve **Kaldır (Orijinale Dön)** butonuna tıklayın. Alınan `.bak` yedekleri geri yüklenir ve mod DLL'leri silinir.

---

## Kaynak Kod Yapısı

- [`src/DualSenseNative.cs`](src/DualSenseNative.cs) — USB & Bluetooth HID sürücüsü, InControl entegrasyonu, titreşim, adaptive triggers ve dinamik lightbar.
- [`src/EyupegrTitle.cs`](src/EyupegrTitle.cs) — Versiyon etiketi ve `DualSenseNative.dll` başlatıcı (müzik kodu içermez).
- [`src/Installer.cs`](src/Installer.cs) — Steam/GOG otomatik algılayan tek dosyalık kurulum ve kaldırma aracı (WinForms + `Mono.Cecil`).

---

Hazırlayan: **Eyüpegr**
