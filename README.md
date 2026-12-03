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
| **Veteriner Hekim 1** | `ayse.demir@vetklinik.com` | `123` |
| **Veteriner Hekim 2** | `mehmet.kaya@vetklinik.com` | `123` |
| **Hasta Sahibi** | `ahmet.yilmaz@example.com` | `123` |

*(Not: Sisteme kayıt ol sayfasından yeni hasta sahibi hesabı da oluşturulabilir.)*

---

## ⚙️ Kurulum ve Çalıştırma

1. **Depoyu klonlayın:**
   ```bash
   git clone <repo-url>
   cd VetKlinikSistemi