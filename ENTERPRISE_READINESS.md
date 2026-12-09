# EMP B2B Otomotiv Yedek Parça Platformu — Kurumsal Teknik Yeterlilik & Pilot Dosyası

**Hedef Kitle:** Kurumsal IT, Bilgi Güvenliği, ERP (SAP / Logo / Mikro / Netsis) ve Satın Alma / İş Birimi Yöneticileri  
**Platform:** ASP.NET Core 9.0 · PostgreSQL · Multi-Tenant SaaS (`schema-per-tenant`)  
**Canlı Vitrin:** `https://b2b.globalveloparts.com`

---

## 1. Yönetici Özeti

**EMP**, otomotiv yedek parça toptancıları, distribütörleri ve servis ağları için geliştirilmiş **çok kiracılı (multi-tenant) kurumsal B2B e-ticaret ve tedarik platformudur**. Eski nesil, yavaş ve mobil uyumsuz B2B portallarının yerine; milisaniye seviyesinde OEM/muadil araması, çoklu depo yönetimi, kademeli iskonto/kampanya motoru, bakiye sipariş, cari ekstre ve standart ERP REST API katmanını tek modern arayüzde birleştirir.

### Temel Ölçek ve Yetkinlik Göstergeleri
| Alan | Mevcut Doğrulanmış Kapasite |
|---|---|
| **Aktif Ürün Kataloğu** | **1.012.432+** parça kaydı (Schaeffler LuK, SACHS, BOSCH, VALEO, GATES, ELRING, TEXTAR, NGK, STARLINE vb.) |
| **OEM Çapraz Referans** | **19,7 Milyon+** indekslenmiş OEM/muadil kaydı (`B-Tree` + `GIN Trigram` ile milisaniye yanıt) |
| **Çoklu Kiracı (Multi-Tenant)** | `TenantModelCacheKeyFactory` ile kiracı başına izole PostgreSQL şeması |
| **B2B Ticari Modüller** | Çoklu depo stok, müşteri grubu fiyatlama, kampanya/sanal sepet, bakiye (stoksuz) sipariş, cari ekstre (PDF/CSV), iade, sanal POS |
| **Çoklu Dil Desteği** | Giriş ve arayüzde çoklu dil desteği (`TR / EN / ES / AR / RU / FR`) |
| **ERP Entegrasyon API'si** | 8 standart REST ucu (`/api/v1/erp/*`), `10/10` uçtan uca canlı test onaylı |

---

## 2. Kurumsal Mimari ve Çok-Kiracılı İzolasyon

```mermaid
flowchart TB
    subgraph Clients["İstemciler & Entegrasyonlar"]
        WEB["Bayi Web / Mobil Portal\n(HTTPS TLS 1.3)"]
        ADMIN["Yönetici & ERP Paneli\n(/Admin/ErpIntegration)"]
        ERP["Kurumsal ERP Sistemleri\n(SAP OData/RFC · Logo · Mikro · Netsis)"]
    end

    subgraph App["EMP Uygulama Katmanı (ASP.NET Core 9.0)"]
        SEC["Güvenlik Katmanı\nOWASP Headers · Cookie Auth · RBAC\nAPI Key (SHA-256) · HMAC-SHA256 · IP Allowlist"]
        TEN["Dinamik Kiracı Çözümleyici\n(Host / Claim / X-Tenant-Code)"]
        API["Standart ERP REST API\n/api/v1/erp/* (Idempotent)"]
        CAT["Arama & Katalog Motoru\n(ICatalogService Soyutlaması)"]
        SEC --> TEN --> API
        TEN --> CAT
    end

    subgraph DB["PostgreSQL Veritabanı (Günlük Otomatik Yedekli)"]
        DBO["dbo Şeması (Ortak Katalog)\nProducts (1M+) · OEMNumbers (19.7M+)\nAllImages · Vehicles · OurCustomers"]
        T1["Kiracı 1 Şeması (İzole)\nOrders · Customers · Inventory\nInvoices · AccountTransactions · Erp*"]
        T2["Kiracı 2 / Pilot Şeması (İzole)\nOrders · Customers · Inventory\nInvoices · AccountTransactions · Erp*"]
    end

    WEB --> SEC
    ADMIN --> SEC
    ERP -->|"HTTPS 443"| SEC
    CAT --> DBO
    API --> T1
    API --> T2
```

- **Tam Veri İzolasyonu:** Her kurumsal müşteri/iştirak kendi PostgreSQL şemasında (`Orders`, `Customers`, `CustomerAccounts`, `Invoices`, `Inventory`, `Discounts`, `ErpIntegrationConfigs`, `ErpProductMappings`, `ErpSyncLogs`) izole çalışır; kiracılar arası veri sızıntısı mimari olarak engellenir.
- **Ölçeklenebilirlik:** Uygulama katmanı durumsuz (stateless) tasarıma uygundur; yüksek trafikte ayrık Uygulama + PostgreSQL + Redis + Load Balancer topolojisine kesintisiz geçiş yapılabilir.

---

## 3. Standart ERP Entegrasyon Katmanı (`/api/v1/erp/*`)

Detaylı teknik sözleşme [ERP_INTEGRATION_SPEC.md](ERP_INTEGRATION_SPEC.md) dosyasında yer alır.

| Özellik | Kurumsal Güvence |
|---|---|
| **ERP Bağımsızlığı** | SAP (OData/RFC/PI-PO), Logo Tiger/Go, Mikro, Netsis ve Dia aynı standart REST uçlarına bağlanır. |
| **Stok Kodu Eşleştirmesi** | `ErpProductMappings` tablosu EMP `ProductKey` ile ERP iç stok kodu (`MATNR` / `ITEMS.CODE`), barkod ve KDV kodunu %100 eşler. |
| **Çift Gönderim Koruması** | `X-Idempotency-Key` + `ErpSyncLogs` unique indeksi ağ kopmalarında mükerrer sipariş/hareket oluşmasını engeller. |
| **Fiyat & KDV Tutarlılığı** | Kiracı bazlı `SourceOfTruthPrice` (`ERP`/`B2B`), `SourceOfTruthStock` ve `VatRoundingMode` (`PerLine`/`Total`) kuralları kuruş farkını sıfırlar. |
| **E-Fatura & Bakiye Sipariş** | GİB `ettn_uuid` desteği ve stoksuz kalemlerde `backorder_quantity` + `BackorderErpStatus` eşlemesi hazır. |
| **Yönetici Kontrol Paneli** | `/Admin/ErpIntegration` üzerinden tek tıkla API Key/HMAC üretimi, IP Allowlist, canlı Heartbeat ve son 50 senkronizasyon logu takibi. |

---

## 4. Bilgi Güvenliği, KVKK ve İş Sürekliliği

- **Kimlik Doğrulama & Yetkilendirme:** Tüm iş modülleri rol bazlı `[Authorize]` korumalıdır; oturum çerezleri `HttpOnly`, `SameSite=Lax`, `Secure` bayraklarıyla sertleştirilmiştir.
- **OWASP HTTP Güvenlik Başlıkları:** `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy` tüm yanıtlarda aktiftir.
- **Kod & Veritabanı Güvenliği:** Parametreli EF Core / PostgreSQL sorguları (sıfır `EF1002` ham SQL riski), kaynak kodda sıfır sabit şifre, sabit zamanlı (`FixedTimeEquals`) kriptografik anahtar/HMAC doğrulaması.
- **Otomatik Yedekleme & Kurtarma:** Canlı sunucuda her gece `03:30`'da sıkıştırılmış (`pg_dump -Fc -Z 6`) otomatik PostgreSQL yedeklemesi (`chmod 600`, 7 günlük rotasyon) ve loglama aktiftir. Kurumsal SLA kapsamında harici obje depolamaya (S3/Azure Blob) off-site replikasyon eklenebilir.
- **Lisanslı Katalog Yol Haritası:** `ICatalogService` soyutlaması sayesinde kurumsal projelerde doğrudan resmi **TecAlliance / TecDoc Web Service** (veya resmi Data Package + VIN-Filter) lisansına kod değişikliği minimumda kalarak geçilir; ayrıca tedarikçi/distribütör Excel/CSV toplu aktarım hattı hazırdır.

---

## 5. Önerilen 60 Günlük Kurumsal Pilot Proje Planı

Kurumsal risk ve yatırım maliyetini minimize etmek için 3 fazlı ölçülebilir pilot modeli önerilir:

| Faz | Süre | Kapsam & Çıktılar |
|---|---|---|
| **Faz 1 — Kurulum & ERP Bağlantısı** | Hafta 1–2 | İzole pilot kiracı şeması açılışı, kurumsal marka/tema uyarlaması, ERP API anahtarı + `ErpProductMappings` ve depo stok/cari eşleştirmesi. |
| **Faz 2 — Kontrollü Canlı Kullanım** | Hafta 3–4 | Seçili bölge veya 15–30 pilot bayi ile canlı OEM/muadil arama, sepet/bakiye sipariş, ERP sipariş onayı (`ack`) ve cari ekstre doğrulaması. |
| **Faz 3 — KPI Değerlendirme & Yaygınlaştırma** | Hafta 5–8 | Arama hızı, dijital sipariş oranı, telefon/WhatsApp çağrı yükü düşüşü ve hata oranının raporlanması; tüm bayi ağına geçiş kararı. |

---

## 6. Canlı Demo Akışı (5 Dakika)
1. **Giriş & Marka Deneyimi:** Çoklu dil destekli giriş ekranı ve kurumsal marka sunumu.
2. **Hızlı Arama & Çapraz Referans:** `"620 3268 00"` gibi bir kodla milisaniyede LuK + SACHS + VALEO + muadiller, ürün görselleri ve araç uyumluluk tablosu (`Marka → Model → Motor/KW/BG`).
3. **B2B Sipariş & Bakiye:** Çoklu depo stok göstergesi, müşteri grubu net fiyatı, kampanya sanal sepeti ve bakiye sipariş.
4. **Finans & Şeffaflık:** Cari Ekstre (KPI kartları, vade yaşlandırma, mutabakat, PDF/CSV).
5. **Kurumsal ERP Yönetimi:** `/Admin/ErpIntegration` ekranında API Key/HMAC güvenliği, canlı heartbeat ve `ErpSyncLogs` denetim izi.
