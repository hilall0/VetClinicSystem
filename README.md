# Veteriner Kliniği Randevu ve Hasta Takip Sistemi
**Öğrenci Adı:** Hilal İrem Patan\
**Bölüm:** Sakarya Üniversitesi — Bilgisayar Mühendisliği\
**Öğrenci Numarası:** B241210001\
**Ders Grubu:** 1B\
**GitHub Bağlantısı:** https://github.com/hilall0/VetClinicSystem
* **Çalışma Ortamı:** ASP.NET Core MVC, Entity Framework Core, PostgreSQL, ASP.NET Core Identity, MCP (`https://localhost:7296/mcp`) \

## 1. Amaç ve Sistem Mimarisi

`VetClinicSystem`, veteriner kliniği operasyonlarını tek bir veri modelinde yönetmek için geliştirilmiş katmanlı bir web uygulamasıdır. Kimlik doğrulama ve rol bazlı yetkilendirme **ASP.NET Core Identity** (`Admin`, `Veteriner`, `Uye`) ile sağlanır.

Ortak klinik iş kuralları (`IClinicService` / `ClinicService`) MVC controller'ları, REST API uçları ve MCP araçları arasında paylaşılarak iş mantığı tutarsızlıklarının önüne geçilir:
- Geçmiş tarih/saate veya mesai dışı saatlere randevu engelleme,
- Hizmet süresi dahil edilerek veteriner hekim çakışma kontrolü,
- Sahiplik (`OwnerId`) ve IDOR koruması (`Access Denied` / `403 Forbid`),
- İlişkili randevu kaydı bulunan hizmet ve veteriner hekimlerin silinmesini engelleme,
- Randevuların `Beklemede` durumunda oluşturulması, `Admin` / `Veteriner` tarafından onay/red ve muayene notu güncellenmesi, `Uye` rolünün yalnızca kendi randevusunu iptal edebilmesi.

---

## 2. Veritabanı Modeli ve ER Diyagramı

- **ApplicationUser (Identity):** `Admin`, `Veteriner`, `Uye` rolleri ve kullanıcı kimlik bilgileri.
- **Pet:** Evcil hayvan kayıtları (`OwnerId` -> `ApplicationUser`); `Appointment` ve `VaccineRecord` ile bire-çok ilişkili.
- **VaccineRecord:** Uygulanan ve yaklaşan aşı kayıtları (`PetId` yabancı anahtarı).
- **Veterinarian:** Hekim bilgileri, uzmanlık alanı ve çalışma saatleri (`WorkStartTime` - `WorkEndTime`); `Service` ile çoka-çok, `Appointment` ile bire-çok ilişkili.
- **Service:** Klinik hizmetleri, süre (`DurationMinutes`) ve ücret (`Price`) bilgisi.
- **Appointment:** Evcil hayvan, veteriner ve hizmeti birleştiren; başlangıç/bitiş zamanı (`StartTime`, `EndTime`), durum (`Beklemede`, `Onaylandi`, `Reddedildi`, `IptalEdildi` vb.) ve muayene notu (`Notes`) tutan randevu kayıtları.

```mermaid
erDiagram
    ApplicationUser ||--o{ Pet : owns
    Pet ||--o{ VaccineRecord : has
    Pet ||--o{ Appointment : books
    Veterinarian ||--o{ Appointment : handles
    Service ||--o{ Appointment : defines
    Veterinarian }o--o{ Service : provides

---

## 3. Roller, CRUD ve Güvenlik Kontrolleri

* **Uye:** Yalnızca kendi hayvanlarını ve randevularını görüntüler; başka üyenin `Id` değerine adres çubuğundan erişimde `Access Denied` alır. Kimliği doğrulanmamış isteklerde `Login` sayfasına yönlendirilir.
* **Veteriner / Admin:** Klinik süreçlerini yönetir; `Admin` kayıtlı hayvanlar adına randevu oluşturabilir.
* **Silme Koruması:** `ServicesController` ve `VeterinariansController` silme işlemlerinde ilişkili randevu kontrolü (`hasAppointments` / `DbUpdateException`) uygulanır.
* **Klinik Asistan (`/Assistant`):** Veritabanındaki aşı takvimi ve uygun slot verilerini sorgulayan dahili arayüz.

--- 

## 4. REST API Raporlama

* **Endpoint:** `GET /api/ClinicApi/reports/service-revenue`
* **İşlev:** Hizmet bazlı randevu adedi ve toplam ciro özetini JSON olarak döndürür.

```json
[
  {
    "serviceId": 1,
    "serviceName": "Genel Muayene",
    "appointmentCount": 5,
    "totalRevenue": 4000.0
  }
]