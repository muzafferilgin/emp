"""
EMP B2B Portal <-> Logo Tiger3 / Go3 / Tiger Enterprise Bridge Agent (v1.0)
- Logo MSSQL tablolarindan guvenli (salt-okunur) stok, fiyat, cari, fatura, ekstre okur
  ve EMP Standart REST API (/api/v1/erp/*) uzerinden senkronize eder.
- EMP'den gelen yeni B2B siparislerini ve Sanal POS tahsilatlarini Logo'nun resmi
  XML formatinda (SALES_ORDERS / ARP_VOUCHERS) cikti klasorune yazar ve ACK gonderir.

Kullanim:
  python logo_bridge.py --config config.json --mode health
  python logo_bridge.py --config config.json --mode all --dry-run
  python logo_bridge.py --config config.json --mode all
"""
import argparse
import datetime
import hashlib
import hmac
import json
import pathlib
import re
import sys
import time
import urllib.error
import urllib.request
import xml.etree.ElementTree as ET


def clean_code(val: str) -> str:
    return re.sub(r"[^A-Za-z0-9]", "", (val or "")).upper()


class EmpClient:
    def __init__(self, cfg: dict, dry_run: bool = False):
        emp = cfg["emp"]
        self.base_url = emp["base_url"].rstrip("/")
        self.tenant_code = emp["tenant_code"]
        self.api_key = emp["api_key"]
        self.hmac_secret = emp.get("hmac_secret") or ""
        self.timeout = int(emp.get("timeout_seconds", 30))
        self.dry_run = dry_run

    def request(self, method: str, path: str, payload=None, idem_key: str | None = None):
        if self.dry_run and method != "GET":
            cnt = len(payload) if isinstance(payload, list) else 1
            print(f"  [DRY-RUN] {method} {path} ({cnt} kayit) - gonderilmedi")
            return 200, {"status": "dry_run", "count": cnt}

        raw = json.dumps(payload, ensure_ascii=False, default=str) if payload is not None else ""
        ts = str(int(time.time()))
        headers = {
            "X-Tenant-Code": self.tenant_code,
            "X-Api-Key": self.api_key,
            "Accept": "application/json",
            "User-Agent": "EMP-LogoBridge/1.0",
        }
        if self.hmac_secret:
            sig = hmac.new(
                self.hmac_secret.encode("utf-8"),
                f"{ts}.{raw}".encode("utf-8"),
                hashlib.sha256,
            ).hexdigest()
            headers["X-Timestamp"] = ts
            headers["X-Signature"] = sig
        if idem_key:
            headers["X-Idempotency-Key"] = idem_key
        data = raw.encode("utf-8") if payload is not None else None
        if data is not None:
            headers["Content-Type"] = "application/json; charset=utf-8"

        req = urllib.request.Request(self.base_url + path, data=data, headers=headers, method=method)
        try:
            with urllib.request.urlopen(req, timeout=self.timeout) as resp:
                txt = resp.read().decode("utf-8", errors="replace")
                return resp.status, json.loads(txt) if txt else {}
        except urllib.error.HTTPError as e:
            txt = e.read().decode("utf-8", errors="replace")
            try:
                return e.code, json.loads(txt)
            except Exception:
                return e.code, {"error": txt[:300]}


class LogoReader:
    def __init__(self, cfg: dict):
        import pyodbc  # Lazy import so --mode health works without pyodbc
        lg = cfg["logo"]
        self.firm = str(lg["firm_no"]).zfill(3)
        self.period = str(lg["period_no"]).zfill(2)
        self.brand_field = lg.get("brand_column", "SPECODE")
        self.partno_field = lg.get("part_number_column", "PRODUCERCODE")
        self.warehouse_map = {str(k): str(v) for k, v in (lg.get("warehouse_map") or {}).items()}
        self.batch_size = int(lg.get("batch_size", 500))

        conn_str = (
            f"DRIVER={{{lg.get('odbc_driver', 'ODBC Driver 17 for SQL Server')}}};"
            f"SERVER={lg['server']};"
            f"DATABASE={lg['database']};"
            f"UID={lg['username']};"
            f"PWD={lg['password']};"
            f"TrustServerCertificate=yes;"
        )
        self.conn = pyodbc.connect(conn_str, timeout=15)

    def close(self):
        self.conn.close()

    def _query(self, sql: str):
        cur = self.conn.cursor()
        cur.execute(sql)
        cols = [c[0] for c in cur.description]
        for row in cur.fetchall():
            yield dict(zip(cols, row))

    def read_product_mappings(self):
        sql = f"""
        SELECT
            I.CODE AS erp_item_code,
            I.NAME AS item_name,
            I.{self.brand_field} AS brand_name,
            I.{self.partno_field} AS producer_code,
            I.VAT AS vat_rate,
            I.ACTIVE AS is_inactive,
            (SELECT TOP 1 B.BARCODE FROM LG_{self.firm}_UNITBARCODE B WHERE B.ITEMREF = I.LOGICALREF) AS barcode
        FROM LG_{self.firm}_ITEMS I
        WHERE I.CARDTYPE IN (1, 10, 11, 12)
          AND I.CODE IS NOT NULL
        """
        out = []
        for r in self._query(sql):
            brand = (r.get("brand_name") or "").strip()
            pno = (r.get("producer_code") or r.get("erp_item_code") or "").strip()
            cln = clean_code(pno)
            if not brand or not cln:
                continue
            out.append({
                "productKey": f"{brand}_{cln}",
                "erpItemCode": str(r["erp_item_code"]).strip(),
                "erpBarcode": (r.get("barcode") or "").strip() or None,
                "erpBrandCode": brand,
                "erpUnitCode": "ADET",
                "erpVatRate": float(r["vat_rate"]) if r.get("vat_rate") is not None else 20.0,
                "isActive": (r.get("is_inactive") == 0),
            })
        return out

    def read_stocks(self):
        sql = f"""
        SELECT
            I.CODE AS erp_item_code,
            S.INVENNO AS wh_no,
            CAST(SUM(S.ONHAND) AS INT) AS qty
        FROM LV_{self.firm}_{self.period}_STINVTOT S
        JOIN LG_{self.firm}_ITEMS I ON I.LOGICALREF = S.STOCKREF
        WHERE S.INVENNO >= 0
        GROUP BY I.CODE, S.INVENNO
        """
        out = []
        for r in self._query(sql):
            wh_key = str(r["wh_no"])
            erp_wh = self.warehouse_map.get(wh_key, wh_key)
            out.append({
                "erpItemCode": str(r["erp_item_code"]).strip(),
                "erpWarehouseCode": erp_wh,
                "stockQuantity": max(0, int(r["qty"] or 0)),
            })
        return out

    def read_prices(self):
        sql = f"""
        SELECT
            I.CODE AS erp_item_code,
            P.PRICE AS price,
            P.PTYPE AS ptype,
            P.CURRENCY AS curr_code
        FROM LG_{self.firm}_PRCLIST P
        JOIN LG_{self.firm}_ITEMS I ON I.LOGICALREF = P.CARDREF
        WHERE P.ACTIVE = 0
          AND (P.ENDDATE IS NULL OR P.ENDDATE >= GETDATE())
        """
        curr_map = {0: "TRY", 160: "TRY", 1: "USD", 20: "EUR"}
        by_code = {}
        for r in self._query(sql):
            code = str(r["erp_item_code"]).strip()
            entry = by_code.setdefault(code, {
                "erpItemCode": code,
                "currency": curr_map.get(int(r["curr_code"] or 0), "TRY"),
            })
            if int(r["ptype"] or 0) == 2:  # 2 = Satis fiyati
                entry["basePrice"] = float(r["price"] or 0)
            elif int(r["ptype"] or 0) == 1:  # 1 = Alis / maliyet fiyati
                entry["costPrice"] = float(r["price"] or 0)
        return list(by_code.values())

    def read_customers(self):
        sql = f"""
        SELECT
            C.LOGICALREF AS ref_id,
            C.CODE AS erp_code,
            C.DEFINITION_ AS company_name,
            C.TAXNR AS tax_no,
            C.TAXOFFICE AS tax_office,
            C.ACTIVE AS is_inactive,
            ISNULL((SELECT SUM(T.DEBIT - T.CREDIT) FROM LV_{self.firm}_{self.period}_CLTOTFIL T WHERE T.CARDREF = C.LOGICALREF AND T.TOTTYP = 1), 0) AS balance
        FROM LG_{self.firm}_CLCARD C
        WHERE C.CARDTYPE IN (1, 3)
          AND C.CODE IS NOT NULL
        """
        out = []
        for r in self._query(sql):
            out.append({
                "erpCustomerCode": str(r["erp_code"]).strip(),
                "erpRefId": str(r["ref_id"]),
                "companyName": (r.get("company_name") or "").strip(),
                "taxNumber": (r.get("tax_no") or "").strip() or None,
                "taxOffice": (r.get("tax_office") or "").strip() or None,
                "currentBalance": float(r.get("balance") or 0),
                "currency": "TRY",
                "isActive": (r.get("is_inactive") == 0),
            })
        return out

    def read_invoices(self, days_back: int = 30):
        sql = f"""
        SELECT
            LOGICALREF AS ref_id,
            FICHENO AS inv_no,
            GUID AS ettn_uuid,
            CAST(DATE_ AS DATE) AS issue_date,
            GROSSTOTAL AS subtotal,
            TOTALVAT AS vat_total,
            NETTOTAL AS net_total,
            CANCELLED AS cancelled
        FROM LG_{self.firm}_{self.period}_INVOICE
        WHERE TRCODE IN (7, 8)
          AND DATE_ >= DATEADD(day, -{int(days_back)}, GETDATE())
        """
        out = []
        for r in self._query(sql):
            out.append({
                "erpInvoiceNo": str(r["inv_no"]).strip(),
                "erpRefId": str(r["ref_id"]),
                "ettnUuid": str(r["ettn_uuid"]).strip() if r.get("ettn_uuid") else None,
                "issueDate": str(r["issue_date"]) if r.get("issue_date") else None,
                "subtotalAmount": float(r["subtotal"] or 0),
                "taxAmount": float(r["vat_total"] or 0),
                "totalAmount": float(r["net_total"] or 0),
                "currency": "TRY",
                "status": "Cancelled" if r.get("cancelled") == 1 else "Open",
            })
        return out

    def read_transactions(self, days_back: int = 30):
        sql = f"""
        SELECT
            F.LOGICALREF AS ref_id,
            C.CODE AS cust_code,
            F.TRANNO AS doc_no,
            F.DATE_ AS tx_date,
            F.SIGN AS sign_flag,
            F.AMOUNT AS amount,
            F.LINEEXP AS descr,
            F.TRCODE AS trcode
        FROM LG_{self.firm}_{self.period}_CLFLINE F
        JOIN LG_{self.firm}_CLCARD C ON C.LOGICALREF = F.CLIENTREF
        WHERE F.CANCELLED = 0
          AND F.DATE_ >= DATEADD(day, -{int(days_back)}, GETDATE())
        """
        out = []
        for r in self._query(sql):
            sign_flag = int(r.get("sign_flag") or 0)  # 0 = Borc, 1 = Alacak
            tx_type = "Fatura" if sign_flag == 0 else "Odeme"
            out.append({
                "erpCustomerCode": str(r["cust_code"]).strip(),
                "erpRefId": f"LOGO-CLF-{r['ref_id']}",
                "erpDocNo": (r.get("doc_no") or "").strip() or None,
                "transactionType": tx_type,
                "amount": float(r.get("amount") or 0),
                "currency": "TRY",
                "description": (r.get("descr") or "").strip(),
                "transactionDate": r["tx_date"].isoformat() if hasattr(r.get("tx_date"), "isoformat") else None,
            })
        return out


def chunked(seq, size):
    for i in range(0, len(seq), size):
        yield seq[i : i + size]


def export_logo_order_xml(order: dict, out_dir: pathlib.Path) -> pathlib.Path:
    """Logo Go3 / Tiger3 'Veri Aktarimi -> XML' ile birebir uyumlu SALES_ORDERS XML uretir."""
    out_dir.mkdir(parents=True, exist_ok=True)
    root = ET.Element("SALES_ORDERS")
    ord_el = ET.SubElement(root, "ORDER_SLIP", DBOP="INS")

    dt_str = (order.get("orderDate") or datetime.datetime.now().isoformat())[:10]
    try:
        dt = datetime.datetime.strptime(dt_str, "%Y-%m-%d").strftime("%d.%m.%Y")
    except Exception:
        dt = datetime.datetime.now().strftime("%d.%m.%Y")

    ET.SubElement(ord_el, "NUMBER").text = f"EMP-{order['orderId']}"
    ET.SubElement(ord_el, "DATE").text = dt
    ET.SubElement(ord_el, "ARP_CODE").text = str(order.get("erpCustomerCode") or "")
    ET.SubElement(ord_el, "ORDER_STATUS").text = "1" if order.get("hasBackorder") else "4"  # 1=Oneri/Onaysiz, 4=Sevkedilebilir
    ET.SubElement(ord_el, "NOTES1").text = f"EMP B2B Siparis #{order['orderId']}"
    if order.get("notes"):
        ET.SubElement(ord_el, "NOTES2").text = str(order["notes"])[:200]

    txs = ET.SubElement(ord_el, "TRANSACTIONS")
    for ln in order.get("lines") or []:
        t = ET.SubElement(txs, "TRANSACTION")
        ET.SubElement(t, "TYPE").text = "0"  # 0 = Malzeme
        ET.SubElement(t, "MASTER_CODE").text = str(ln.get("erpItemCode") or ln.get("productKey") or "")
        ET.SubElement(t, "QUANTITY").text = str(ln.get("quantity") or 0)
        ET.SubElement(t, "PRICE").text = f"{float(ln.get('unitPriceNet') or 0):.4f}"
        ET.SubElement(t, "VAT_RATE").text = f"{float(ln.get('vatRate') or 20):.2f}"
        ET.SubElement(t, "UNIT_CODE").text = "ADET"

    out_path = out_dir / f"emp_order_{order['orderId']}.xml"
    ET.ElementTree(root).write(out_path, encoding="utf-8", xml_declaration=True)
    return out_path


def export_logo_payment_xml(payment: dict, out_dir: pathlib.Path) -> pathlib.Path:
    """Logo Go3 / Tiger3 'Veri Aktarimi -> XML' uyumlu ARP_VOUCHERS (Kredi Karti Tahsilat) XML uretir."""
    out_dir.mkdir(parents=True, exist_ok=True)
    root = ET.Element("ARP_VOUCHERS")
    v = ET.SubElement(root, "ARP_VOUCHER", DBOP="INS")

    dt_str = (payment.get("paymentDate") or datetime.datetime.now().isoformat())[:10]
    try:
        dt = datetime.datetime.strptime(dt_str, "%Y-%m-%d").strftime("%d.%m.%Y")
    except Exception:
        dt = datetime.datetime.now().strftime("%d.%m.%Y")

    ET.SubElement(v, "NUMBER").text = f"EMPPAY-{payment['paymentId']}"
    ET.SubElement(v, "DATE").text = dt
    ET.SubElement(v, "TYPE").text = "70"  # 70 = Kredi Karti Fisi
    ET.SubElement(v, "NOTES1").text = f"EMP Sanal POS #{payment['paymentId']} / Siparis #{payment.get('orderId')}"

    txs = ET.SubElement(v, "TRANSACTIONS")
    t = ET.SubElement(txs, "TRANSACTION")
    ET.SubElement(t, "ARP_CODE").text = str(payment.get("erpCustomerCode") or "")
    ET.SubElement(t, "CREDIT").text = f"{float(payment.get('amount') or 0):.2f}"
    ET.SubElement(t, "DESCRIPTION").text = f"EMP POS {payment.get('transactionId') or payment['paymentId']}"

    out_path = out_dir / f"emp_payment_{payment['paymentId']}.xml"
    ET.ElementTree(root).write(out_path, encoding="utf-8", xml_declaration=True)
    return out_path


def main():
    ap = argparse.ArgumentParser(description="EMP <-> Logo Tiger/Go Bridge Agent")
    ap.add_argument("--config", default="config.json", help="Konfigurasyon JSON dosya yolu")
    ap.add_argument(
        "--mode",
        default="all",
        choices=["all", "health", "products", "stock", "prices", "customers", "invoices", "transactions", "orders", "payments"],
    )
    ap.add_argument("--dry-run", action="store_true", help="Gercek yazma/gonderim yapmadan test et")
    args = ap.parse_args()

    cfg = json.loads(pathlib.Path(args.config).read_text(encoding="utf-8"))
    emp = EmpClient(cfg, dry_run=args.dry_run)
    run_ts = str(int(time.time()))

    # 1. Health check
    st, js = emp.request("GET", "/api/v1/erp/health")
    print(f"[HEALTH] HTTP {st} -> {js}")
    if st != 200:
        print("HATA: EMP API baglantisi basarisiz. config.json icindeki api_key / tenant_code / hmac_secret degerlerini kontrol edin.")
        sys.exit(1)
    if args.mode == "health":
        return

    modes = {args.mode} if args.mode != "all" else {
        "products", "stock", "prices", "customers", "invoices", "transactions", "orders", "payments"
    }

    # DB-reading modes
    db_modes = modes & {"products", "stock", "prices", "customers", "invoices", "transactions"}
    if db_modes:
        logo = LogoReader(cfg)
        try:
            if "products" in db_modes:
                rows = logo.read_product_mappings()
                print(f"[PRODUCTS] Logo'dan {len(rows)} stok eslesmesi okundu.")
                for idx, batch in enumerate(chunked(rows, logo.batch_size)):
                    st, js = emp.request("POST", "/api/v1/erp/products/map", batch, idem_key=f"logo-map-{run_ts}-{idx}")
                    print(f"  batch {idx+1}: HTTP {st} {js}")

            if "stock" in db_modes:
                rows = logo.read_stocks()
                print(f"[STOCK] Logo'dan {len(rows)} depo stok satiri okundu.")
                for idx, batch in enumerate(chunked(rows, logo.batch_size)):
                    st, js = emp.request("POST", "/api/v1/erp/stock/batch", batch, idem_key=f"logo-stk-{run_ts}-{idx}")
                    print(f"  batch {idx+1}: HTTP {st} {js}")

            if "prices" in db_modes:
                rows = logo.read_prices()
                print(f"[PRICES] Logo'dan {len(rows)} fiyat satiri okundu.")
                for idx, batch in enumerate(chunked(rows, logo.batch_size)):
                    st, js = emp.request("POST", "/api/v1/erp/prices/batch", batch, idem_key=f"logo-prc-{run_ts}-{idx}")
                    print(f"  batch {idx+1}: HTTP {st} {js}")

            if "customers" in db_modes:
                rows = logo.read_customers()
                print(f"[CUSTOMERS] Logo'dan {len(rows)} cari kart okundu.")
                for idx, batch in enumerate(chunked(rows, logo.batch_size)):
                    st, js = emp.request("POST", "/api/v1/erp/customers/upsert", batch, idem_key=f"logo-cst-{run_ts}-{idx}")
                    print(f"  batch {idx+1}: HTTP {st} {js}")

            if "invoices" in db_modes:
                days = int(cfg["logo"].get("sync_days_back", 30))
                rows = logo.read_invoices(days_back=days)
                print(f"[INVOICES] Logo'dan son {days} gunluk {len(rows)} fatura okundu.")
                for idx, batch in enumerate(chunked(rows, logo.batch_size)):
                    st, js = emp.request("POST", "/api/v1/erp/invoices/upsert", batch, idem_key=f"logo-inv-{run_ts}-{idx}")
                    print(f"  batch {idx+1}: HTTP {st} {js}")

            if "transactions" in db_modes:
                days = int(cfg["logo"].get("sync_days_back", 30))
                rows = logo.read_transactions(days_back=days)
                print(f"[TRANSACTIONS] Logo'dan son {days} gunluk {len(rows)} cari hareket okundu.")
                for idx, batch in enumerate(chunked(rows, logo.batch_size)):
                    st, js = emp.request("POST", "/api/v1/erp/transactions/batch", batch, idem_key=f"logo-tx-{run_ts}-{idx}")
                    print(f"  batch {idx+1}: HTTP {st} {js}")
        finally:
            logo.close()

    # EMP -> Logo Order XML export
    if "orders" in modes:
        st, js = emp.request("GET", "/api/v1/erp/orders/pending?take=50")
        orders = js.get("orders") or []
        print(f"[ORDERS] EMP'de bekleyen {len(orders)} siparis bulundu.")
        out_dir = pathlib.Path(cfg["logo"].get("order_xml_out_dir", "./orders_out"))
        for o in orders:
            if args.dry_run:
                print(f"  [DRY-RUN] Siparis #{o['orderId']} -> {out_dir}\\emp_order_{o['orderId']}.xml")
                continue
            xml_path = export_logo_order_xml(o, out_dir)
            ack_st, ack_js = emp.request(
                "POST",
                f"/api/v1/erp/orders/{o['orderId']}/ack",
                {"erpOrderNo": f"EMP-{o['orderId']}", "erpRefId": xml_path.name, "status": "Synced"},
                idem_key=f"logo-ord-ack-{o['orderId']}",
            )
            print(f"  Siparis #{o['orderId']} -> {xml_path} | ACK HTTP {ack_st} {ack_js}")

    # EMP -> Logo Payment XML export
    if "payments" in modes:
        st, js = emp.request("GET", "/api/v1/erp/payments/pending?take=50")
        payments = js.get("payments") or []
        print(f"[PAYMENTS] EMP'de bekleyen {len(payments)} Sanal POS tahsilati bulundu.")
        out_dir = pathlib.Path(cfg["logo"].get("payment_xml_out_dir", "./payments_out"))
        for p in payments:
            if args.dry_run:
                print(f"  [DRY-RUN] Tahsilat #{p['paymentId']} -> {out_dir}\\emp_payment_{p['paymentId']}.xml")
                continue
            xml_path = export_logo_payment_xml(p, out_dir)
            ack_st, ack_js = emp.request(
                "POST",
                f"/api/v1/erp/payments/{p['paymentId']}/ack",
                {"erpRefId": xml_path.name, "status": "Synced"},
                idem_key=f"logo-pay-ack-{p['paymentId']}",
            )
            print(f"  Tahsilat #{p['paymentId']} -> {xml_path} | ACK HTTP {ack_st} {ack_js}")


if __name__ == "__main__":
    main()
