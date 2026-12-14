# EMP ↔ Logo Tiger3 / Go3 Entegrasyon Köprüsü Kurulum Rehberi

Bu paket, **Logo Tiger3 / Go3 / Tiger Enterprise** kullanan firmaların yerel MSSQL sunucusunda çalışarak EMP B2B Portalı ile **çift yönlü ve güvenli** veri alışverişi yapmasını sağlar.

## Güvenlik Garantisi
- Logo veritabanına **yalnızca salt-okunur (`SELECT`)** bağlanır; Logo tablolarına asla doğrudan `INSERT/UPDATE` yapmaz.
- EMP'den gelen yeni siparişleri ve Sanal POS tahsilatlarını Logo'nun resmi **XML Aktarım formatında** (`SALES_ORDERS` / `ARP_VOUCHERS`) çıktı klasörüne yazar.
- Firewall'da gelen port açılmaz; yalnızca giden HTTPS (`443`) ile EMP API'sine bağlanır.

## 5 Dakikada Kurulum
1. Logo sunucusunda **Python 3.10+** ve **ODBC Driver 17 for SQL Server** kurulu olduğundan emin olun.
2. Bağımlılığı kurun:
   ```powershell
   pip install pyodbc
   ```
3. `config.example.json` dosyasını `config.json` olarak kopyalayın ve doldurun:
   - `emp.api_key`: EMP Yönetici Paneli → **Ayarlar → ERP Entegrasyonu** ekranından üretilen anahtar.
   - `logo.server`, `database`, `username`, `password`, `firm_no` (ör. `001`), `period_no` (ör. `01`).
4. Önce sadece bağlantıyı test edin:
   ```powershell
   python logo_bridge.py --config config.json --mode health
   ```
5. Ardından **yazma yapmadan (Dry-Run)** tüm Logo verilerinin okunmasını test edin:
   ```powershell
   python logo_bridge.py --config config.json --mode all --dry-run
   ```
6. Sorunsuzsa ilk canlı senkronizasyonu çalıştırın:
   ```powershell
   python logo_bridge.py --config config.json --mode all
   ```
7. Her 5 dakikada otomatik çalışması için PowerShell'i Yönetici olarak açıp çalıştırın:
   ```powershell
   .\install_windows_task.ps1
   ```
