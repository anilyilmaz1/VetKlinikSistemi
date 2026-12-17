# Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci Numarası:** B241200001
- **Adı Soyadı:** Anıl Yılmaz
- **Ders Grubu:** 1. Öğretim A
- **GitHub Bağlantısı:** https://github.com/anilyilmaz1/VetKlinikSistemi

---

## 1. Projenin Tanıtımı

Sakarya Minik Dostlar Veteriner Kliniği için hazırlanan bu web uygulamasında hayvan sahipleri evcil hayvanlarını kaydeder, hekimin boş saatlerine göre randevu alır ve aşı karnesini takip eder. Hekimler randevuları onaylar, muayene notu ve aşı kaydı girer. Yönetici klinik bilgilerini, hizmetleri ve hekimleri yönetir.

Uygulama bir **MCP sunucusu** da içerir. Bir yapay zekâ asistanı, giriş yapan kullanıcının aşı takvimini sorgulayabilir ve onun adına randevu oluşturabilir.

### Roller

| Rol | Yapabildikleri |
| :--- | :--- |
| **Admin** | Klinik bilgileri, hizmetler ve hekimler; tüm randevuları görme, ciro raporu |
| **Veteriner** | Kendi randevularını onaylama/reddetme, muayene notu, aşı kaydı, çalışma saatleri |
| **Üye (hayvan sahibi)** | Evcil hayvanlar, randevu alma/değiştirme/iptal etme, aşı karnesi |

### Temel iş kuralları

- Randevu "Bekliyor" durumunda oluşur, hekim onaylar veya reddeder.
- Bitiş saati hizmet süresinden hesaplanır, çakışma kontrolü bu aralığa göre yapılır.
- Randevu yalnızca hekimin çalışma saatleri içinde alınabilir.
- Saati değiştirilen randevu yeniden hekim onayına düşer.
- Üyeler yalnızca kendi hayvanlarını ve randevularını görebilir.

### Kullanılan teknolojiler

ASP.NET Core MVC (.NET 10), C#, Entity Framework Core (Code First, Migration), LINQ, SQL Server, ASP.NET Core Identity, ModelContextProtocol.AspNetCore, Bootstrap 5, HTML5, CSS3, JavaScript, jQuery

### Katmanlar

MVC sayfaları, REST API ve MCP araçları randevu kurallarını aynı servisten kullanır:

```mermaid
flowchart LR
    A[MVC Sayfaları] --> S[AppointmentService]
    B[REST API] --> S
    B --> C[ClinicService]
    M[MCP Araçları] --> S
    M --> C
    C --> S
    S --> D[(SQL Server)]
    C --> D
```

---

## 2. Kurulum

Gerekenler: .NET 10 SDK ve SQL Server Express.

```bash
git clone https://github.com/anilyilmaz1/VetKlinikSistemi
cd VetKlinikSistemi
dotnet run --project VetKlinik.Web
```

SQL Server örneğinizin adı farklıysa `VetKlinik.Web/appsettings.json` içindeki `DefaultConnection` değerini düzenleyin. İlk çalıştırmada veritabanı ve örnek veriler otomatik oluşturulur. Adres: `http://localhost:5150`

### Test hesapları

| Rol | E-posta | Şifre |
| :--- | :--- | :--- |
| Admin | `b241200001@sakarya.edu.tr` | `sau` |
| Veteriner | `vet.ayse@vetklinik.com` | `sau` |
| Veteriner | `vet.mehmet@vetklinik.com` | `sau` |
| Üye | `hasta@vetklinik.com` | `sau` |

---

## 3. Veritabanı Modeli (ER Diyagramı)

```mermaid
erDiagram
    ApplicationUser ||--o{ Pet : "sahibi"
    ApplicationUser ||--o| Veterinarian : "hekim hesabı"
    Clinic ||--o{ Veterinarian : "çalıştırır"
    Clinic ||--o{ VetService : "sunar"
    Veterinarian ||--o{ VeterinarianService : "verir"
    VetService ||--o{ VeterinarianService : "verilir"
    Veterinarian ||--o{ VeterinarianAvailability : "çalışma saati"
    Pet ||--o{ Appointment : "alınır"
    Veterinarian ||--o{ Appointment : "bakar"
    VetService ||--o{ Appointment : "kapsar"
    Pet ||--o{ VaccinationRecord : "aşıları"
    Veterinarian |o--o{ VaccinationRecord : "uygular"

    ApplicationUser {
        string Id PK
        string FullName
        string Email
        string Address
    }
    Clinic {
        int Id PK
        string Name
        string Address
        string Phone
        time OpeningTime
        time ClosingTime
    }
    VetService {
        int Id PK
        int ClinicId FK
        string Name
        int DurationMinutes
        decimal Price
    }
    Veterinarian {
        int Id PK
        string UserId FK
        int ClinicId FK
        string FullName
        string Specialization
    }
    VeterinarianService {
        int VeterinarianId PK, FK
        int VetServiceId PK, FK
    }
    VeterinarianAvailability {
        int Id PK
        int VeterinarianId FK
        int DayOfWeek
        time StartTime
        time EndTime
        bool IsAvailable
    }
    Pet {
        int Id PK
        string OwnerId FK
        string Name
        string Species
        string Breed
        date BirthDate
        decimal WeightKg
        string PhotoUrl
    }
    VaccinationRecord {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        string VaccineName
        date AdministeredDate
        date NextDueDate
    }
    Appointment {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        int VetServiceId FK
        date AppointmentDate
        time StartTime
        time EndTime
        int DurationMinutes
        decimal Price
        int Status
        string ExaminationNotes
    }
```

- Hekim ve hizmet arasında çoka çok ilişki vardır, `VeterinarianService` ara tablosuyla kurulur.
- Süre ve ücret randevuya da yazılır. Böylece hizmetin ücreti sonradan değişse bile eski randevular etkilenmez.

---

## 4. Ekran Görüntüleri

### Ana sayfa
![Ana sayfa](docs/ana-sayfa.png)

### Randevu alma
![Randevu alma](docs/randevu-al.png)

### Randevularım
![Randevularım](docs/randevularim.png)

### Aşı karnesi ve muayene geçmişi
![Aşı karnesi](docs/asi-karnesi.png)

### Veteriner hekim paneli
![Hekim paneli](docs/hekim-paneli.png)

### Muayene ve aşı kaydı
![Muayene ekranı](docs/muayene.png)

### Admin paneli
![Admin paneli](docs/admin-paneli.png)

---

## 5. REST API

| Metot | Adres | Açıklama | Yetki |
| :--- | :--- | :--- | :--- |
| POST | `/api/auth/token` | E-posta ve şifreyle token alır | Herkes |
| GET | `/api/clinic/veterinarians?specialization=` | Hekimleri listeler, uzmanlığa göre filtreler | Herkes |
| GET | `/api/clinic/services?maxPrice=` | Hizmetleri listeler, ücrete göre filtreler | Herkes |
| GET | `/api/clinic/available-veterinarians?serviceId=&date=` | Tarih ve hizmete göre uygun hekimleri ve boş saatleri getirir | Herkes |
| GET | `/api/clinic/pets/{id}/history` | Hayvanın randevularını ve aşılarını getirir | Sahibi, Admin |
| GET | `/api/clinic/appointments/{id}` | Randevu detayını getirir | Sahibi, Admin |
| POST | `/api/clinic/appointments` | Randevu oluşturur | Giriş yapan kullanıcı |
| GET | `/api/clinic/stats` | Hizmete göre randevu sayısı ve ciro | Admin |

**Durum kodları:** 200 başarılı, 201 kayıt oluştu, 400 geçersiz istek veya dolu saat, 401 token yok, 403 yetki yok, 404 kayıt yok veya başkasına ait.

### Örnek istek ve cevap

```http
POST /api/clinic/appointments
Authorization: Bearer <token>
Content-Type: application/json

{
  "petId": 1,
  "veterinarianId": 1,
  "serviceId": 1,
  "date": "2026-12-22",
  "startTime": "11:00"
}
```

```http
HTTP/1.1 201 Created
Location: http://localhost:5150/api/clinic/appointments/12

{
  "id": 12,
  "petName": "Boncuk",
  "date": "2026-12-22",
  "startTime": "11:00",
  "endTime": "11:30",
  "serviceName": "Genel Sağlık Muayenesi",
  "veterinarianName": "Dr. Vet. Ayşe Demir",
  "durationMinutes": 30,
  "price": 450.00,
  "status": "Bekliyor",
  "ownerNotes": null,
  "examinationNotes": null
}
```

Aynı saat için istek tekrarlanırsa:

```http
HTTP/1.1 400 Bad Request

{ "message": "Seçilen saat dilimi dolu. Lütfen başka bir saat seçiniz." }
```

---

## 6. MCP Sunucusu

Adres: `http://localhost:5150/mcp` (Streamable HTTP)

| Araç | Açıklama | Tür |
| :--- | :--- | :--- |
| `hekimleri_listele(uzmanlik?)` | Hekimleri ve verdikleri hizmetleri listeler | Okuma |
| `uygun_saatler(hizmetId, tarih)` | O gün boş olan hekim ve saatleri listeler | Okuma |
| `asi_takvimi(hayvanAdi)` | Hayvanın geçmiş ve yaklaşan aşılarını getirir | Okuma |
| `muayene_gecmisi(hayvanAdi)` | Randevuları ve muayene notlarını getirir | Okuma |
| `randevu_olustur(hayvanAdi, hekimId, hizmetId, tarih, saat, aciklama?)` | "Bekliyor" durumunda randevu oluşturur, uygun değilse nedenini açıklar | **Yazma** |

**Yetkilendirme:** Sunucu geçerli token olmadan 401 döndürür. Kullanıcı araç parametresinden değil token'dan belirlenir, bu yüzden hayvan sorguları ve randevu oluşturma yalnızca o kullanıcının hayvanlarıyla çalışır.

### MCP Inspector ile bağlanma

1. `POST /api/auth/token` ile token alın.
2. `npx @modelcontextprotocol/inspector` komutunu çalıştırın.
3. Adres olarak `http://localhost:5150/mcp` girin, `Authorization: Bearer <token>` başlığını ekleyip bağlanın.

### Aşı takvimi sorgusu
![asi_takvimi aracı](docs/mcp-asi-takvimi.png)

### Randevu oluşturma
![randevu_olustur aracı](docs/mcp-randevu.png)

### Dolu saatte uyarı
![Çakışma uyarısı](docs/mcp-cakisma.png)