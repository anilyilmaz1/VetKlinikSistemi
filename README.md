# 🐾 Sakarya Minik Dostlar Veteriner Kliniği — Randevu ve Sağlık Takip Sistemi

ASP.NET Core 10.0 MVC, Entity Framework Core, SQL Server ve Model Context Protocol (MCP) teknolojileri kullanılarak geliştirilmiş, rol tabanlı (Admin, Veteriner Hekim, Hasta Sahibi) kapsamlı veteriner klinik yönetim sistemidir.

---

## 🚀 Kullanılan Teknolojiler

- **Framework:** .NET 10.0 LTS (ASP.NET Core MVC & Web API)
- **Veritabanı & ORM:** Microsoft SQL Server, Entity Framework Core (Code-First & Migrations)
- **Kimlik Doğrulama & Yetkilendirme:** ASP.NET Core Identity (Rol Bazlı Erişim Kontrolü + IDOR Güvenlik Koruması)
- **Arayüz:** Bootstrap 5, Razor Views, Responsive Tasarım
- **Yapay Zekâ Entegrasyonu:** `ModelContextProtocol.AspNetCore` (HTTP/SSE MCP Sunucusu)

---

## 🧩 Temel Özellikler & Modüller

### 1. Yönetici (Admin) Paneli
- **Klinik & Hizmet Yönetimi:** Klinik çalışma saatleri, iletişim bilgileri ile veterinerlik hizmetlerinin (muayene, aşı, cerrahi vb.) süre ve ücret tanımlamaları.
- **Veteriner Hekim Yönetimi:** Sisteme yeni veteriner hekim ekleme, uzmanlık alanı belirleme, çalışma gün/saatlerini tanımlama ve hekim kaydı silme.
- **Randevu Denetimi:** Klinikteki tüm randevuları görüntüleme ve durum takibi.

### 2. Veteriner Hekim Paneli
- **Randevu Yönetimi:** Kendisine atanan randevuları onaylama, reddetme veya tamamlama.
- **Muayene & Teşhis Kaydı:** Tamamlanan randevular için ayrıntılı muayene ve teşhis notları girme.
- **Dijital Aşı Karnesi Yönetimi:** Evcil hayvanlara uygulanan aşıları kaydetme, sonraki doz tarihini belirleme, mevcut aşı kayıtlarını güncelleme ve silme.

### 3. Hasta Sahibi (Müşteri) Paneli
- **Evcil Hayvan Profili:** Evcil dostların (tür, ırk, doğum tarihi vb.) kaydını oluşturma ve yönetme.
- **Çakışma Kontrollü Online Randevu:** Seçilen tarih, hizmet süresi ve hekimin çalışma saatlerine göre uygun randevu oluşturma.
- **Sağlık Geçmişi & Aşı Karnesi:** Evcil hayvanların geçmiş muayene notlarını ve aşı takvimini görüntüleme.

---

## 🔐 Varsayılan Test Hesapları

Uygulama ilk kez çalıştırıldığında `DbInitializer` otomatik olarak veritabanını oluşturur ve örnek verileri yükler:

| Rol | E-Posta | Şifre |
| :--- | :--- | :--- |
| **Admin** | `b241200001@sakarya.edu.tr` | `sau` |
| **Veteriner Hekim 1** | `vet.ayse@vetklinik.com` | `sau` |
| **Veteriner Hekim 2** | `vet.mehmet@vetklinik.com` | `sau` |
| **Hasta Sahibi** | `hasta@vetklinik.com` | `sau` |

*(Not: Sisteme kayıt ol sayfasından yeni hasta sahibi hesabı da oluşturulabilir.)*

---

## ⚙️ Kurulum ve Çalıştırma

1. **Depoyu klonlayın:**
   ```bash
   git clone <repo-url>
   cd VetKlinikSistemi
   ```

2. **Veritabanı bağlantı dizesini kontrol edin:**
   `VetKlinik.Web/appsettings.json` dosyasındaki `DefaultConnection` alanının yerel SQL Server (`LocalDB` veya `SQLEXPRESS`) ayarlarınızla uyumlu olduğundan emin olun.

3. **Uygulamayı başlatın:**
   ```bash
   dotnet watch --project VetKlinik.Web
   ```
   *(Uygulama açılışta migration işlemlerini ve başlangıç verilerini otomatik uygular.)*

4. **Tarayıcıdan erişin:**
   - Web Arayüzü: `http://localhost:5150`
   - MCP Sunucu Uç Noktası: `http://localhost:5150/mcp`

---

## 🔌 REST API Uç Noktaları (LINQ Sorguları)

Sistem dış istemciler için JSON formatında REST API uç noktaları sunar:

- `GET /api/VetApi/veterinarians` — Hekimleri uzmanlık alanı (`?specialization=`) ve çalışma gününe göre filtreler.
- `GET /api/VetApi/services` — Klinik hizmetlerini, sürelerini ve fiyat listesini döndürür.
- `GET /api/VetApi/appointments/summary` — Tarih aralığı ve duruma göre randevu istatistiklerini sunar.
- `GET /api/VetApi/vaccinations/upcoming` — Yaklaşan aşı dozlarını listeler.

---

## 🤖 MCP (Model Context Protocol) Yapay Zekâ Entegrasyonu

Uygulama, yapay zekâ asistanlarının (Claude Desktop, VS Code Copilot vb.) klinik verilerini doğrudan sorgulayabilmesi için **`/mcp`** adresinde standart HTTP MCP sunucusu barındırır.

### Tanımlı Yapay Zekâ Araçları (`ClinicMcpTools`)
1. `get_veterinarians_and_services`: Hekimleri, uzmanlık alanlarını, çalışma saatlerini ve hizmet fiyatlarını listeler.
2. `get_pet_vaccination_schedule`: Evcil hayvan adına göre aşı geçmişini ve sonraki doz tarihlerini getirir.
3. `get_pet_examination_history`: Evcil hayvanın geçmiş muayene notlarını ve teşhis kayıtlarını sorgular.
4. `get_available_slots_for_date`: Belirli bir tarih (`YYYY-AA-GG`) için uygun hekimleri ve aktif randevu yoğunluğunu listeler.

### VS Code / MCP İstemci Bağlantı Ayarı
```json
{
  "servers": {
    "vet-klinik": {
      "type": "http",
      "url": "http://localhost:5150/mcp"
    }
  }
}
```