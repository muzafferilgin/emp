# EMP B2B Portal — Standart ERP Entegrasyon Spesifikasyonu (v1.0)

Bu doküman, **EMP Multi-Tenant B2B Otomotiv Yedek Parça Portalı** ile kurumsal ERP sistemleri (**SAP, Logo Tiger/Go, Mikro, Netsis, Dia** ve özel ERP'ler) arasında **sıfır uyumsuzluk / çift yönlü güvenli entegrasyon** için standart mimariyi, güvenlik modelini, veri sözleşmelerini ve veritabanı şemasını tanımlar.

---

## 1. Mimari Yaklaşım (ERP-Bağımsız Standart Katman)

EMP, kiracı başına izole PostgreSQL şeması (`schema-per-tenant`) kullanır. Her kiracı (toptancı/distribütör) kendi ERP sistemini bağımsız olarak bağlayabilir:

```mermaid
flowchart LR
    subgraph OnPrem["Müşteri ERP (Yerel / Bulut)"]
        ERP1["SAP (OData / RFC / PI-PO)"]
        ERP2["Logo / Mikro / Netsis (MSSQL)"]
        AGENT["ERP Bridge Agent\n(Hafif Windows/Linux Servis)"]
        ERP2 <--> AGENT
    end

    subgraph EMP["EMP B2B Cloud (ASP.NET Core 9.0)"]
        API["Standart ERP REST API\n/api/v1/erp/*\n(API Key + HMAC-SHA256 + Idempotency)"]
        OUTBOX["ErpSyncLogs\n(Audit & Idempotency Defteri)"]
        MAP["ErpProductMappings\n(ProductKey ↔ ErpItemCode)"]
        TENANT["Kiracı Şeması\nOrders · Inventory · Customers\nInvoices · AccountTransactions"]
        API <--> OUTBOX
        API <--> MAP
        API <--> TENANT
    end

    ERP1 <-->|"HTTPS TLS 1.3"| API
    AGENT <-->|"HTTPS TLS 1.3\n(Dış port açmadan)"| API
```

> **Neden Bridge/Agent + Standart REST API?**  
> Türkiye'deki on-premise ERP sunucuları dış internete kapalıdır. Müşteri sunucusuna kurulan hafif bir Agent yalnızca giden HTTPS (`443`) üzerinden EMP API'sine bağlanır; firewall'da gelen port açılmasına gerek kalmaz. SAP gibi kurumsal sistemler ise doğrudan OData/Middleware üzerinden aynı `/api/v1/erp/*` uçlarına bağlanır.

---

## 2. Güvenlik ve Kimlik Doğrulama Modeli

Her `/api/v1/erp/*` isteği aşağıdaki güvenlik katmanlarından geçer:

| Katman | Mekanizma | Açıklama |
|---|---|---|
| **Kiracı İzolasyonu** | `X-Tenant-Code` | İsteğin hangi kiracı şemasına yönleneceğini belirler. |
| **API Anahtarı** | `X-Api-Key` | Kiracıya özel üretilir, veritabanında yalnızca `SHA-256` özeti (`ErpIntegrationConfigs.api_key_hash`) saklanır. |
| **İmza Doğrulama** | `X-Signature` (HMAC-SHA256) + `X-Timestamp` | İstek gövdesi + zaman damgası imzalanır; Replay saldırısı (±5 dk) ve veri tahrifatı engellenir. |
| **Tekrar Koruması** | `X-Idempotency-Key` | Ağ kopması/tekrar deneme durumunda aynı siparişin veya hareketin 2 kez işlenmesini %100 engeller (`ErpSyncLogs.idempotency_key` UNIQUE). |
| **Ağ Kısıtı** | IP Allowlist | Kurumsal kiracılarda yalnızca izinli ERP/VPN çıkış IP'lerine izin verilir. |

---

## 3. Uyumsuzluğu Sıfıra İndiren 6 Temel Kural

1. **Stok Kodu Eşleştirmesi (`ErpProductMappings`):** EMP'nin evrensel katalog anahtarı (`ProductKey`, ör. `Schaeffler LuK_620326800`) ile ERP'nin iç stok kodu (`erp_item_code`, ör. `LUK-620326800` veya SAP `MATNR`) + barkod + birim + KDV kodu ayrı bir harita tablosunda tutulur.
2. **Tek Gerçek Kaynak (*Source of Truth*):** Her kiracı `ErpIntegrationConfigs` tablosunda stok ve fiyat otoritesini (`ERP` veya `B2B`) net seçer; iki sistemin birbirini ezmesi engellenir.
3. **Kuruş / KDV Yuvarlama Birliği:** `vat_rounding_mode` (`PerLine` veya `Total`) ayarı ERP ile birebir eşlenir; e-Fatura/e-Arşiv kesiminde 1 kuruşluk fark dahi çıkmaz.
4. **Bakiye (Stoksuz) Sipariş Eşlemesi:** Stoksuz/kısmi stoklu kalemlerde `OrderItems.backorder_quantity` alanı doldurulur; ERP'ye `ErpIntegrationConfigs.backorder_erp_status` (ör. `PENDING_APPROVAL` / `BACKORDER`) statüsüyle aktarılır.
5. **E-Fatura / GİB Uyumluluğu:** `Invoices.ettn_uuid` alanı GİB e-Fatura/e-Arşiv ETTN numarasını saklar; bayiler portaldan gerçek fatura numarası ve ETTN ile mutabakat yapar.
6. **Durum Takibi & Yeniden Deneme:** Her kayıt `erp_ref_id`, `erp_sync_status` (`Pending` → `Synced` / `Failed`) ve `erp_last_synced_at` taşır; başarısız aktarımlar `ErpSyncLogs` üzerinden izlenir ve kayıpsız yeniden denenir.

---

## 4. Standart REST API Uçları (`/api/v1/erp/*`)

| Yön | Metot & Uç | Amaç |
|---|---|---|
| **ERP → EMP** | `POST /api/v1/erp/products/map` | ERP stok kodlarını (`erp_item_code`, `barcode`, `vat_rate`) EMP `ProductKey` ile eşleştirir. |
| **ERP → EMP** | `POST /api/v1/erp/stock/batch` | Depo bazlı (`erp_warehouse_code`) delta/toplu stok günceller (1–5 dk periyot). |
| **ERP → EMP** | `POST /api/v1/erp/prices/batch` | Liste fiyatı, döviz ve müşteri grubu özel fiyat/iskontolarını günceller. |
| **ERP → EMP** | `POST /api/v1/erp/customers/upsert` | Cari kart, vergi no, kredi limiti ve açık hesap bakiyesini senkronize eder. |
| **ERP → EMP** | `POST /api/v1/erp/invoices/upsert` | Kesilen faturaları (`erp_invoice_no`, `ettn_uuid`, vade) portala yazar. |
| **ERP → EMP** | `POST /api/v1/erp/transactions/batch` | Cari ekstre hareketlerini (fatura, tahsilat, havale, iade) aktarır. |
| **EMP → ERP** | `GET /api/v1/erp/orders/pending` | ERP'ye henüz aktarılmamış (`erp_sync_status = 'Pending'`) siparişleri çeker. |
| **ERP → EMP** | `POST /api/v1/erp/orders/{orderId}/ack` | Siparişin ERP'ye alındığını (`erp_order_no`, `erp_ref_id`, durum) teyit eder. |

### Örnek Sipariş JSON Sözleşmesi (`GET /api/v1/erp/orders/pending`)

```json
{
  "orderId": 10482,
  "idempotencyKey": "ord-global_velo_parts-10482",
  "orderDate": "2026-12-09T12:15:00Z",
  "erpCustomerCode": "120.01.0045",
  "currency": "TRY",
  "exchangeRate": 1.0,
  "subtotalAmount": 4250.00,
  "taxAmount": 850.00,
  "totalAmount": 5100.00,
  "hasBackorder": true,
  "lines": [
    {
      "lineNo": 1,
      "productKey": "Schaeffler LuK_620326800",
      "erpItemCode": "LUK-620326800",
      "quantity": 2,
      "backorderQuantity": 1,
      "unitPriceNet": 2125.00,
      "vatRate": 20.0,
      "erpWarehouseCode": "MERKEZ"
    }
  ]
}
```

---

## 5. Veritabanı Şema Hazırlığı (Kiracı Bazlı)

Aşağıdaki tablolar ve ek kolonlar tüm kiracı şemalarına (`global_velo_parts`, `deneme_velo_parts`, `dbo`) geriye dönük tam uyumlu (additive-only) olarak uygulanmıştır:

- **Yeni Tablolar:** `ErpProductMappings`, `ErpSyncLogs`, `ErpIntegrationConfigs`
- **Genişletilen Mevcut Tablolar:** `Customers`, `Orders`, `OrderItems`, `Invoices`, `AccountTransactions`, `SupplierWarehouses`, `Inventory`
