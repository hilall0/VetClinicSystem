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

![ER Diyagramı](VetClinicSystem/docs/er-diagram.png)

---

## 3. Roller, CRUD, Onay Akışı ve Güvenlik Kontrolleri

- **Uye:** Yalnızca kendi evcil hayvanlarını ve randevularını görüntüler; başka üyenin `Id` değerine adres çubuğundan erişimde `Access Denied` / `403` alır. Kendi randevularını yalnızca `IptalEdildi` durumuna çekebilir. Kimliği doğrulanmamış isteklerde `Login` sayfasına yönlendirilir.
- **Veteriner / Admin:** Klinik süreçlerini yönetir, `UpdateStatus` üzerinden randevuları onaylar/reddeder ve muayene/randevu notu girer. `Admin` kayıtlı hayvanlar adına randevu oluşturabilir.
- **Silme Koruması:** `ServicesController` ve `VeterinariansController` silme işlemlerinde ilişkili randevu kontrolü (`hasAppointments` / `DbUpdateException`) uygulanır.
- **Klinik Asistan (`/Assistant`):** Veritabanındaki aşı takvimi ve uygun slot verilerini sorgulayan dahili arayüz.
- **API Güvenliği ve Gizli Bilgiler:** `ClinicApiController` `[Authorize]` ile korunur; hizmet-ciro rapor ucu yalnızca `Admin` ve `Veteriner` rollerine açıktır. Veritabanı parolaları ve gizli anahtarlar depoya eklenmemiştir.

---

## 4. REST API ve Raporlama (`api/ClinicApi`)

API uçları entity yerine DTO (`PetDto`, `AppointmentDto`, `AvailableSlotDto`, `ServiceRevenueReportDto`, `CreateAppointmentApiRequest`, `UpdateAppointmentStatusApiRequest`) döndürür ve uygun HTTP durum kodlarını (`200`, `201`, `400`, `403`, `404`) kullanır.

| Metot | Uç (Endpoint) | Açıklama |
| --- | --- | --- |
| `GET` | `/api/ClinicApi/pets` | `species`, `name`, `minWeight` ile LINQ filtreleme |
| `GET` | `/api/ClinicApi/pets/{id}` | Tekil evcil hayvan detayı (`404` / `403`) |
| `GET` | `/api/ClinicApi/appointments` | `status`, `veterinarianId`, `petId`, `date` filtreli liste |
| `GET` | `/api/ClinicApi/available-slots` | Seçili hizmet ve tarih için uygun saatler |
| `GET` | `/api/ClinicApi/reports/service-revenue` | Hizmet bazlı randevu adedi ve ciro özeti (`Admin`, `Veteriner`) |
| `POST` | `/api/ClinicApi/appointments` | Ortak kurallarla yeni randevu (`201 Created`) |
| `PATCH` | `/api/ClinicApi/appointments/{id}/status` | Durum ve muayene notu güncelleme |

**Örnek İstek & Cevap (`GET /api/ClinicApi/reports/service-revenue` — örnek yanıt):**
```json
[
  {
    "serviceId": 1,
    "serviceName": "Genel Muayene",
    "appointmentCount": 5,
    "totalRevenue": 4000.0
  }
]
```

--- 

## 5. MCP (Model Context Protocol) Sunucusu ve Araçlar

Uygulama, `ModelContextProtocol.AspNetCore` paketini kullanarak HTTP transport üzerinden `/mcp` ucunda bir MCP sunucusu yayınlar (`app.MapMcp("/mcp").RequireAuthorization()`). Tüm araçlar MVC ve REST API ile aynı `IClinicService` katmanını kullanır.

| Araç Adı | Tür | Parametreler | Açıklama |
| --- | --- | --- | --- |
| `get_available_slots` | Okuma | `serviceId`, `date` | Hizmet süresi, veteriner çalışma saatleri ve mevcut randevu çakışmalarını dikkate alarak uygun randevu saatlerini döndürür. |
| `get_vaccine_schedule` | Okuma | `petName` | Evcil hayvan adına göre geçmiş ve yaklaşan aşı takvimini döndürür (`Uye` rolünde yalnızca kendi hayvanına ait veriyi getirir). |
| `create_clinic_appointment` | Yazma | `petId`, `veterinarianId`, `serviceId`, `startTime`, `notes?` | Sahiplik, geçmiş tarih, mesai saati ve çakışma kontrollerinden geçerse `Beklemede` durumunda yeni randevu oluşturur. |

### MCP Test Notu
Yerel ortamda Node.js / MCP Inspector kurulu olmadığı için `/mcp` ucu PowerShell üzerinden HTTP JSON-RPC (`tools/list` ve `tools/call`) istekleriyle test edilmiştir. Test ekran görüntüleri alınırken yerel geliştirmede yetkilendirme geçici olarak devre dışı bırakılmış; teslim sürümünde `ClinicMcpTools.cs` içindeki geçici bypass kaldırılarak `RequireAuthorization()` ve kullanıcı sahiplik kontrolleri aktif bırakılmıştır.

---

## 6. Ekran Görüntüleri

- **Veritabanı ER Diyagramı (pgAdmin):** ![ER Diyagramı](VetClinicSystem/docs/er-diagram.png)
- **Üye Paneli (Girişli Ana Sayfa):** ![Üye Paneli](VetClinicSystem/docs/uye-paneli.png)
- **MCP — `get_vaccine_schedule` Çıktısı:** ![MCP Aşı Takvimi](VetClinicSystem/docs/mcp-asi-takvimi.png)
- **MCP — `get_available_slots` Çıktısı:** ![MCP Uygun Saatler](VetClinicSystem/docs/mcp-uygun-saatler.png)
- **MCP — `create_clinic_appointment` Çıktısı:** ![MCP Randevu Oluşturma](VetClinicSystem/docs/mcp-randevu-olustur.png)
- **MCP — Yetkisiz Erişim (Login Yönlendirmesi):** ![MCP Yetkisiz Erişim](VetClinicSystem/docs/mcp-yetkisiz.png)
- **MCP — Yetkili `tools/list` Çıktısı:** ![MCP Araç Listesi](VetClinicSystem/docs/mcp-tools-list.png)
- **MCP — Sahiplik İzolasyonu (`Pamuk` / `Mavi`):** Pamuk kendi kaydı olduğu için getirilirken, Mavi yetkisiz olduğu için bulunamadı/erişim reddi döner.
![MCP Sahiplik İzolasyonu](VetClinicSystem/docs/mcp-sahiplik-izolasyonu.png)
- **Admin Paneli / Silme Koruması:** ![Admin Paneli](VetClinicSystem/docs/admin-paneli.png) ![Silme Koruması](VetClinicSystem/docs/silme-korumasi.png)
- **Veteriner Onay / Muayene Notu Ekranı:** ![Veteriner Paneli](VetClinicSystem/docs/veteriner-paneli.png)
- **IDOR / Yetkisiz Erişim (`Access Denied` / `403`):** ![Access Denied](VetClinicSystem/docs/access-denied.png)
---

## 7. Yerel Kurulum ve Çalıştırma

1. Depoyu klonlayın ve PostgreSQL bağlantı bilgisini kullanıcı gizli anahtarları (`User Secrets`) veya ortam değişkeni olarak `DefaultConnection` adıyla tanımlayın (parolaları repoya eklemeyin):
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=VetClinicDb;Username=postgres;Password=YOUR_PASSWORD"
   ```

2. Veritabanı migration'larını uygulayın: 
    ```bash
    dotnet ef database update
    ```

3. Uygulamayı derleyin ve başlatın (DbInitializer başlangıçta Admin, Veteriner ve Uye rolleri ile örnek verileri oluşturur):
    ```bash
    dotnet build
    dotnet run
    ```

4. Uygulama açıldıktan sonra tarayıcıdan https://localhost:7296 adresine gidin; MCP uç noktası https://localhost:7296/mcp üzerinden yayınlanır.


