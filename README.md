# VetKlinik - Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci No:** b241210057
- **Ad Soyad:** Kerem Özen
- **Ders Grubu:** 1B
- **GitHub:** https://github.com/kerezemn/webprog-odev

Web Programlama dersi 2026-2027 Güz dönemi proje ödevi.

## Proje Hakkında

ASP.NET Core MVC (.NET 10) ile yaptığım bir veteriner kliniği randevu ve hasta takip sistemi.
Kliniklerin hizmetleri, veteriner hekimler, evcil hayvanların aşı/muayene geçmişi ve randevular yönetilebiliyor.

Neler var:

- Klinik ve hizmet tanımlama (çalışma saatleri, hizmet süresi ve ücreti)
- Veteriner hekimler: uzmanlık alanları, verebildiği hizmetler, haftalık müsaitlik saatleri
- Üye olan hayvan sahipleri birden fazla evcil hayvan ekleyebiliyor (fotoğraf isteğe bağlı), aşı kayıtları tutuluyor ve yaklaşan/geciken aşılar gösteriliyor
- Randevu alırken hizmet ve tarih seçilince boş saatler listeleniyor. Hekimin müsaitliği, klinik saatleri ve diğer randevular (hizmet süresi dahil) kontrol ediliyor, uygun değilse sebebi yazılıyor
- Randevu "Bekliyor" olarak oluşuyor, admin ya da ilgili hekim onaylıyor/reddediyor. Hekim tamamlanan randevuya muayene notu giriyor
- Admin paneli, REST API ve bir MCP sunucusu

Kullanılan teknolojiler: ASP.NET Core MVC (.NET 10), C#, Entity Framework Core (Code First, Migration), SQLite, LINQ,
ASP.NET Core Identity, ModelContextProtocol.AspNetCore, Bootstrap 5, jQuery.

## Çalıştırma

.NET 10 SDK gerekli.

```bash
cd VetKlinik
dotnet run
```

`http://localhost:5230` adresinden açılıyor. İlk açılışta veritabanı (vetklinik.db) migration ile oluşturuluyor ve örnek veriler ekleniyor.

| Rol | E-posta | Şifre |
|---|---|---|
| Admin | b241210057@sakarya.edu.tr | sau |
| Veteriner | ayse.vet@vetklinik.com | vet123 |
| Veteriner | mehmet.vet@vetklinik.com | vet123 |
| Üye | uye@vetklinik.com | uye123 |

Bağlantı dizesinde şifre yok (SQLite). API anahtarları uygulama içinden üretiliyor, veritabanında sadece hash'i tutuluyor.

## Roller

- **Admin:** klinik, hizmet, hekim, uzmanlık ve müsaitlik CRUD işlemleri, tüm randevuları görme ve onaylama, rapor
- **Veteriner:** kendisine alınan randevuları onaylar/reddeder, muayene notu girer, sadece kendi hastalarını görür
- **Üye:** kendi hayvanlarını ve aşı kayıtlarını yönetir, randevu alır/iptal eder

Bir üye adres çubuğunda id değiştirerek başkasının hayvanını veya randevusunu açmaya çalışırsa 404 alıyor.
Sorguların hepsi kullanıcının erişebildiği kayıtlarla sınırlı (`EvcilHayvanServisi.Erisilebilir`, `RandevuServisi.Erisilebilir`).

## Veritabanı Modeli

```mermaid
erDiagram
    AspNetUsers ||--o{ EvcilHayvan : sahibi
    AspNetUsers |o--o| Veteriner : hesap
    Klinik ||--o{ Hizmet : sunar
    Klinik ||--o{ Veteriner : calisir
    Veteriner }o--o{ Uzmanlik : VeterinerUzmanliklari
    Veteriner }o--o{ Hizmet : VeterinerHizmetleri
    Veteriner ||--o{ Musaitlik : calisma_saatleri
    EvcilHayvan ||--o{ AsiKaydi : asilar
    EvcilHayvan ||--o{ Randevu : alir
    Veteriner ||--o{ Randevu : verir
    Hizmet ||--o{ Randevu : tur

    AspNetUsers {
        string Id PK
        string Email
        string AdSoyad
        string ApiTokenHash
    }
    Klinik {
        int Id PK
        string Ad
        string Adres
        time AcilisSaati
        time KapanisSaati
    }
    Hizmet {
        int Id PK
        int KlinikId FK
        string Ad
        int SureDakika
        decimal Ucret
    }
    Uzmanlik {
        int Id PK
        string Ad
    }
    Veteriner {
        int Id PK
        int KlinikId FK
        string KullaniciId FK
        string AdSoyad
        string Unvan
    }
    Musaitlik {
        int Id PK
        int VeterinerId FK
        int Gun
        time Baslangic
        time Bitis
    }
    EvcilHayvan {
        int Id PK
        string SahipId FK
        string Ad
        string Tur
        string Irk
        date DogumTarihi
        double Kilo
    }
    AsiKaydi {
        int Id PK
        int EvcilHayvanId FK
        string AsiAdi
        date YapildigiTarih
        date SonrakiDozTarihi
    }
    Randevu {
        int Id PK
        int EvcilHayvanId FK
        int VeterinerId FK
        int HizmetId FK
        datetime Baslangic
        datetime Bitis
        decimal Ucret
        string Durum
        string MuayeneNotu
    }
```

Notlar:
- Randevuya o anki hizmet süresi ve ücreti kopyalanıyor, hizmetin fiyatı sonradan değişse de eski randevular etkilenmiyor.
- `Bitis` alanını da tuttum, çakışma kontrolü `mevcut.Baslangic < yeni.Bitis && yeni.Baslangic < mevcut.Bitis` şeklinde tek koşul oluyor.
- Randevusu olan hekim, hizmet veya hayvan silinemiyor (geçmiş kayıtlar kaybolmasın diye).

## Servis Katmanı

İş kuralları `Services` klasöründe. MVC controller'ları, API controller'ları ve MCP araçları aynı servisleri kullanıyor:

- `RandevuServisi`: boş saat hesabı, uygunluk/çakışma kontrolü, randevu oluşturma, iptal, onay/red, muayene notu
- `EvcilHayvanServisi`: hangi kullanıcı hangi hayvanı görebilir
- `AsiServisi`: aşı takvimi (geçmiş, yaklaşan, geciken)
- `KatalogServisi`: hizmet/hekim listeleri ve rapor

Randevu kontrolleri:
1. Hekim seçilen hizmeti veriyor mu
2. Tarih geçmişte mi, 90 günden ileri mi
3. Başlangıç + hizmet süresi klinik saatlerine ve hekimin müsaitliğine sığıyor mu
4. Hekimin bekleyen/onaylı başka bir randevusuyla çakışıyor mu
5. Aynı hayvanın o saatte başka randevusu var mı

## Ekran Görüntüleri

Ana sayfa (üye girişi)
![](docs/ekran-goruntuleri/01-ana-sayfa-uye.png)

Üye ol (client side validation)
![](docs/ekran-goruntuleri/02-kayit.png)

Evcil hayvan detayı, aşı takvimi ve muayene geçmişi
![](docs/ekran-goruntuleri/03-evcil-hayvan-detay.png)

Randevu alma, boş saatler jQuery ile geliyor
![](docs/ekran-goruntuleri/04-randevu-al.png)

Çakışma uyarısı
![](docs/ekran-goruntuleri/05-randevu-cakisma-uyarisi.png)

Randevularım
![](docs/ekran-goruntuleri/06-randevularim.png)

Hekim paneli
![](docs/ekran-goruntuleri/07-hekim-paneli.png)

Admin paneli
![](docs/ekran-goruntuleri/08-admin-paneli.png)

Hekim müsaitlik saatleri
![](docs/ekran-goruntuleri/09-hekim-musaitlik.png)

Rapor sayfası (veriyi REST API'den alıyor)
![](docs/ekran-goruntuleri/10-rapor-rest-api.png)

Hizmet yönetimi
![](docs/ekran-goruntuleri/11-hizmetler.png)

## REST API

API entity değil DTO döndürüyor. Tarayıcıda giriş yapılmışsa cookie ile, dışarıdan ise Profil sayfasından alınan
API anahtarı ile (`Authorization: Bearer vk_...`) kullanılabiliyor.

| Metot | Adres | Yetki | Açıklama |
|---|---|---|---|
| GET | /api/hizmetler | herkes | hizmet listesi (`klinikId`, `arama` filtreleri) |
| GET | /api/hizmetler/{id} | herkes | hizmet detayı |
| GET | /api/veterinerler | herkes | tüm hekimler (`uzmanlik`, `klinikId`, `hizmetId` filtreleri) |
| GET | /api/veterinerler/{id} | herkes | hekim detayı ve müsaitlik saatleri |
| GET | /api/veterinerler/uygun?hizmetId=&tarih= | herkes | o tarihte hizmet için uygun hekimler ve boş saatler |
| GET | /api/evcilhayvanlar | giriş | kullanıcının hayvanları |
| GET | /api/evcilhayvanlar/{id}/asilar | giriş | aşı geçmişi ve yaklaşan aşılar |
| GET | /api/randevular | giriş | randevular (`durum`, `gelecek` filtreleri) |
| GET | /api/randevular/{id} | giriş | randevu detayı |
| POST | /api/randevular | üye, admin | randevu oluştur |
| POST | /api/randevular/{id}/onayla | admin, hekim | onayla |
| POST | /api/randevular/{id}/reddet | admin, hekim | reddet |
| POST | /api/randevular/{id}/iptal | sahibi | iptal |
| GET | /api/raporlar/hizmetler?baslangic=&bitis= | admin | hizmet türüne göre randevu sayısı ve ciro |

Kullanılan durum kodları: 200, 201 (oluşturma), 204, 400 (geçersiz istek/çakışma), 401, 403, 404.

Örnek istek:

```http
POST /api/randevular
Authorization: Bearer vk_...
Content-Type: application/json

{ "evcilHayvanId": 1, "hizmetId": 2, "veterinerId": 1, "baslangic": "2026-12-21T14:00:00" }
```

Cevap (201 Created, `Location: /api/randevular/5`):

```json
{
  "id": 5, "evcilHayvanId": 1, "evcilHayvanAdi": "Pamuk", "hizmetId": 2, "hizmetAdi": "Karma Aşı",
  "veterinerId": 1, "veterinerAdi": "Dr. Ayşe Yılmaz", "baslangic": "2026-12-21T14:00:00",
  "bitis": "2026-12-21T14:20:00", "sureDakika": 20, "ucret": 750, "durum": "Bekliyor",
  "sahipNotu": null, "redNedeni": null, "muayeneNotu": null
}
```

Aynı hekime aynı saatlerde ikinci bir istek gelirse 400 dönüyor:

```json
{
  "title": "Randevu oluşturulamadı.", "status": 400,
  "errors": { "randevu": ["Dr. Ayşe Yılmaz 21.12.2026 14:00-14:20 arasında başka bir randevuda."] }
}
```

## MCP Sunucusu

`/mcp` adresinde ModelContextProtocol.AspNetCore paketiyle yazılmış bir MCP sunucusu var (`Mcp/VetKlinikAraclari.cs`).
Araçlar kendi içinde iş kuralı içermiyor, yukarıdaki servisleri çağırıyor.

Sadece API anahtarı ile bağlanılabiliyor, anahtar kimin ise araçlar sadece onun verisini döndürüyor.
Örneğin başka bir üye "Pamuk" için aşı takvimi isterse "size ait bir evcil hayvan bulunamadı" cevabı geliyor.

| Araç | Parametreler | Açıklama |
|---|---|---|
| hizmetleri_listele | arama (opsiyonel) | hizmetler |
| uygun_saatler | hizmetId, tarih | o gün boş olan hekimler ve saatler |
| hayvanlarim | - | kullanıcının hayvanları |
| asi_takvimi | hayvanAdi | geçmiş ve yaklaşan aşılar |
| randevularim | sadeceGelecek | kullanıcının randevuları |
| randevu_olustur | hayvanAdi, hizmetId, veterinerId, tarih, saat, not | "Bekliyor" durumunda randevu oluşturur, çakışma varsa sebebini ve o günün boş saatlerini döner |
| randevu_iptal | randevuId | randevuyu iptal eder |

Test etmek için:
1. Uygulamaya `uye@vetklinik.com` ile girip Profil sayfasından API anahtarı oluştur
2. `npx @modelcontextprotocol/inspector` çalıştır
3. Transport: Streamable HTTP, URL: `http://localhost:5230/mcp`, header olarak `Authorization: Bearer vk_...` ekle ve bağlan

VS Code için `.vscode/mcp.json`:

```json
{
  "servers": {
    "vetklinik": {
      "type": "http",
      "url": "http://localhost:5230/mcp",
      "headers": { "Authorization": "Bearer vk_..." }
    }
  }
}
```

MCP Inspector'dan `asi_takvimi` aracının çağrılması:

![](docs/ekran-goruntuleri/12-mcp-inspector.png)
