# CLAUDE.md — EMP / Global Velo Parts B2B UI Design Guide

This repository is an **ASP.NET Core 9 MVC + PostgreSQL** multi-tenant B2B automotive spare-parts portal (`https://b2b.globalveloparts.com`).

## 1. Branch & Git Workflow
- **Active UI branch:** `feature/velo-v2-adapt`
- **NEVER commit directly to `main`.** Always branch from `feature/velo-v2-adapt` (e.g., `git checkout -b design/velo-ui`) and open a Pull Request or push to your feature branch.
- Do **NOT** commit local artifacts, `DataProtection-Keys/`, `VeloB2B/`, or `appsettings*.json` secrets.

## 2. Design System (VeloB2B Theme)
All storefront styling lives in `wwwroot/css/velo-theme.css` (loaded by `Views/Shared/_Layout.cshtml` with `<body class="velo-app">`).
- **Colors (CSS variables in `velo-theme.css`):**
  - Primary Navy: `var(--v-nv)` (`#0B2545`)
  - Accent Emerald: `var(--v-gr)` (`#128058`), hover `var(--v-grh)` (`#0E6A48`), soft tint `var(--v-grb)`
  - Danger Red: `var(--v-rd)` (`#C8102E`)
  - Surface / Background / Border / Text: `var(--v-sf)`, `var(--v-bg)`, `var(--v-ln)`, `var(--v-ink)`, `var(--v-mut)`
- **Typography:** Headings use `'Plus Jakarta Sans', sans-serif`; body uses `'Source Sans 3', sans-serif`; part/OE/EAN numbers use `.font-monospace`.
- **Dark Mode:** Always use `var(--v-*)` CSS tokens instead of hardcoded `#ffffff`, `#000000`, or `#0054A6` so `:root[data-theme="dark"]` works automatically.
- **Reusable Velo Components (already defined in `velo-theme.css`):**
  - `.velo-wrap` (max-width page container)
  - `.velo-hero`, `.velo-hero-bc`, `.velo-hero-sub`, `.velo-hero-search`, `.velo-btn-go`
  - `.velo-filter-card`, `.velo-filter-head`, `.velo-filter-body`
  - `.velo-toolbar`, `.velo-pager-bar`
  - `.velo-prod-card`, `.velo-prod-imgbox`, `.velo-brand-pill`, `.velo-found-pill`
  - `.velo-stock-ok`, `.velo-stock-no`, `.velo-price-main`
  - `.velo-qty-join`, `.velo-btn-add`, `.velo-btn-detail`

## 3. Files Safe to Edit for UI / Design
- `wwwroot/css/velo-theme.css`
- `Views/Shared/_Layout.cshtml`
- `Views/Shared/Components/B2BHeader/Default.cshtml`
- `Views/Shared/Components/CartSummary/Default.cshtml`
- `Views/Account/Login.cshtml`, `Views/Account/Orders.cshtml`, `Views/Account/OrderDetail.cshtml`
- `Views/Home/Index.cshtml`, `Views/Home/Search.cshtml`, `Views/Home/Details.cshtml`, `Views/Home/CategoryResults.cshtml`
- `Views/Cart/Index.cshtml`, `Views/Checkout/Index.cshtml`

## 4. Protected Files & Contracts (DO NOT BREAK)
- **Do NOT modify backend logic:** `Controllers/`, `Models/`, `Services/`, `Data/`, `Program.cs`, `scratch/`.
- **Do NOT modify the Admin panel:** `Views/Admin/` and `Views/Shared/_AdminLayout.cshtml` must remain untouched.
- **Preserve all Razor bindings:** Keep `@model`, `@Html.AntiForgeryToken()`, `asp-controller`, `asp-action`, `name="..."`, and `data-*` attributes intact.
- **Preserve critical JavaScript hooks:**
  - **Home (`Views/Home/Index.cshtml`):** `#brandSelect`, `#modelSelect`, `#engineSelect`, `#vinInput`, `#btnSearchVin`, `#btnSearchVehicle`, `.td-sidebar-veh-types`, Select2 & vehicle technical specs/category tree scripts. Never introduce unescaped single quotes (`'`) inside JS single-quoted strings.
  - **Search (`Views/Home/Search.cshtml`):** `#number-type-select-override`, `.filter-brand-checkbox`, `.filter-category-checkbox`, `.select-all-btn`, `#btn-reset-filters`, `#toggle-view-list`, `#toggle-view-table`, `#toggle-discount-view`, `#toggle-vat-view`, `.price-val-display-dahil`, `.price-val-display-haric`, `.vat-subtitle-dahil`, `.vat-subtitle-haric`, `.discount-badge-field`, `.original-price-field`, `.dec-qty`, `.inc-qty`, `.qty-input`, `.form-qty-val`, `.add-to-cart-form`, `.global-number-trigger`, `#globalContextMenu`.
  - **Details (`Views/Home/Details.cshtml`):** `#mainProductImage`, `.thumbnail-item`, `#oeFilterSelect`, `#oeTable`, `.oe-row`, `.btn-qty-minus`, `.btn-qty-plus`, `.input-qty`, `#globalTabs`, `.global-tab-link`, `.global-tab-pane`, `#vehiclesLoading`, `#vehiclesFilterContainer`, `#vehicleBrandFilter`, `#vehiclesAccordion`, `#vehiclesEmpty`.
- **No external broken placeholder URLs:** Use inline SVG data URIs (`data:image/svg+xml,...`) or local `/img/velo/` assets instead of external `placehold.co` or `cdn.globalveloparts.com` fallback URLs.
