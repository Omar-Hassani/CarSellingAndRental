<div align="center">

# 🚗 CarHub — Car Selling & Rental Platform

**A bilingual (English / Arabic) web platform for buying and renting cars, with online deposits and local AI — built with ASP.NET Core MVC.**

Customers browse the catalogue, reserve a car with a 10% online deposit, and chat with an AI assistant that searches the real inventory.
Administrators run the fleet, bookings and sales from a dashboard with a live notification bell.

![.NET](https://img.shields.io/badge/.NET-7.0-512BD4?logo=dotnet&logoColor=white)
![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core-MVC-512BD4?logo=dotnet&logoColor=white)
![EF Core](https://img.shields.io/badge/EF%20Core-7.0-6DB33F)
![SQLite](https://img.shields.io/badge/SQLite-003B57?logo=sqlite&logoColor=white)
![Bootstrap](https://img.shields.io/badge/Bootstrap-5.3%20RTL-7952B3?logo=bootstrap&logoColor=white)
![Ollama](https://img.shields.io/badge/AI-Ollama%20%C2%B7%20Qwen%202.5-000000)
![Languages](https://img.shields.io/badge/UI-English%20%7C%20%D8%A7%D9%84%D8%B9%D8%B1%D8%A8%D9%8A%D8%A9-C8102E)

<img src="docs/screenshots/home-en.png" alt="CarHub home page" width="900">

</div>

---

## 📑 Table of Contents

- [Highlights](#-highlights)
- [Screenshots](#-screenshots)
- [Features](#-features)
- [Online Deposits](#-online-deposits)
- [AI Features](#-ai-features)
- [Tech Stack](#-tech-stack)
- [Getting Started](#-getting-started)
- [Demo Accounts & Test Card](#-demo-accounts--test-card)
- [Configuration](#️-configuration)
- [Project Structure](#️-project-structure)
- [How It Works](#-how-it-works)
- [Switching to SQL Server](#️-switching-to-sql-server)
- [Image Credits](#️-image-credits)

---

## ⭐ Highlights

| | |
|---|---|
| 💳 **Online deposits** | A 10% deposit is *held* on the card when a customer buys or books, *charged* when the admin accepts, and *released* automatically if it's declined, withdrawn or the car is sold to someone else. |
| 🔔 **Notifications** | A bell for customers and admins: new requests, approvals, refunds, cancelled bookings — each readable in English or Arabic. |
| 🤖 **Local AI, free** | A tool-calling shopping assistant, a smart search that understands whole sentences (including colours), and AI tools for admins — all running on a local Qwen 2.5 model through Ollama. |
| 🛡️ **Model suggests, code verifies** | Every AI answer is checked in code: prices, car links and search filters can't be invented by the model. |
| 🌍 **Real Arabic support** | A full right-to-left layout, 500+ translations, Arabic brand names and Arabic-Indic digits understood everywhere. |
| ✅ **Safe business rules** | No double bookings, a sold car disappears from the site, and completing a sale or a hand-over is final. |

---

## 📸 Screenshots

### Storefront

| Home page (English) | Home page (Arabic, right-to-left) |
|:---:|:---:|
| ![Home page in English](docs/screenshots/home-en.png) | ![Home page in Arabic](docs/screenshots/home-ar.png) |
| **Smart search with a colour** — *"I want a white Toyota"* | **Car details** |
| ![Smart search understands brand and colour](docs/screenshots/smart-search-ar.png) | ![Car details page](docs/screenshots/car-details-en.png) |

### Online deposits

| Purchase request with a 10% deposit | Printable deposit receipt |
|:---:|:---:|
| ![Purchase form with deposit payment](docs/screenshots/purchase-deposit-en.png) | ![Deposit receipt](docs/screenshots/receipt-en.png) |
| **Rental booking** — booked dates are refused with the first free day | **AI assistant** answering from the live inventory |
| ![Rental booking with deposit and booked dates](docs/screenshots/rental-deposit-ar.png) | ![AI shopping assistant](docs/screenshots/assistant-en.png) |

### Admin panel

| Dashboard | Notification bell |
|:---:|:---:|
| ![Admin dashboard](docs/screenshots/admin-dashboard-en.png) | ![Admin notification bell](docs/screenshots/admin-notifications-en.png) |
| **Purchase requests** with deposit status and actions | **Rentals** (Arabic) with deposit status and actions |
| ![Admin purchase requests](docs/screenshots/admin-purchases-en.png) | ![Admin rentals in Arabic](docs/screenshots/admin-rentals-ar.png) |

<p align="center"><b>Add / edit car with AI tools</b> — price suggestion from the k-nearest similar cars<br><br>
<img src="docs/screenshots/admin-car-ai-en.png" alt="Admin car form with AI price suggestion" width="700"></p>

---

## ✨ Features

### 👤 For customers

- **Car catalogue** — filter by buy / rent, make, body type, fuel, transmission, seats, **colour** and price; sort by newest, price, year or mileage; paginated.
- **AI smart search** — type what you want in one sentence, in English or Arabic, and the filters are applied for you.
- **AI shopping assistant** — a chat on every page that finds real cars, checks availability and calculates rental prices.
- **Buy a car with a deposit** — send a purchase request at the listed price and pay a 10% deposit online; follow it in *My Purchases* with a printable receipt.
- **Rent a car with a deposit** — pick dates, see the total, the deposit and the amount due at pick-up update live, and pay the deposit online. Dates already booked are refused with the **first day the car is free**.
- **Notifications** — a bell in the navigation bar for approvals, refunds and cancelled bookings.
- **Personal area** — *My Rentals*, *My Purchases*, receipts, notifications and an editable profile.
- **Accounts** — registration, sign-in with "remember me", lockout after repeated failed attempts.
- **English and Arabic** — one button switches the whole site (and the admin panel) with a full right-to-left layout.
- **Responsive design** — desktop, tablet and mobile.

### 🛠️ For administrators (`/Admin`)

- **Dashboard** — cars, pending rentals and purchase requests, unread messages, rental and sales revenue, latest activity.
- **Notification bell** — every new request, booking and withdrawal, linked straight to the item.
- **Car management** — add, edit, delete, hide or feature cars; upload a photo (JPG / JFIF / PNG / WEBP / GIF, up to 5 MB) or use an image URL; AI tools in the form.
- **Purchase requests** — *Accept* (charges the deposit, hides the car, closes the other requests and refunds their holds, cancels upcoming bookings), *Decline*, *Complete sale* (final) or *Cancel approval* (refund, car shown again).
- **Rentals** — *Confirm* (charges the deposit), *Decline*, *Car picked up* (final, not before the pick-up day) or *Cancel confirmation* (refund).
- **Users and messages** — registered users, and an inbox for the contact form with reply by email.

---

## 💳 Online Deposits

Buying and renting follow the same **authorize → capture** flow that real payment gateways use:

```mermaid
flowchart LR
    A[Customer sends a request<br/>or books a car] -->|10% held on the card| B(Pending)
    B -->|Admin accepts / confirms<br/>deposit charged| C(Accepted / Confirmed)
    B -->|Admin declines or customer withdraws<br/>hold released| D(Declined / Withdrawn)
    C -->|Customer receives the car<br/>and pays the rest| E(Completed — final)
    C -->|Admin cancels the approval<br/>deposit refunded| D
```

| Deposit state | Meaning | When |
|---|---|---|
| **Held on card** | Reserved on the card, not charged | The request or booking is sent |
| **Charged** | Paid to the dealer | The admin accepts / confirms |
| **Released** | The hold is removed, nothing charged | Declined, withdrawn, or the car was sold to another buyer |
| **Refunded** | Charged, then given back | The admin cancels an approval |

**Rules worth knowing**

- **Final steps:** after *Complete sale* or *Car picked up* nothing can be undone from the website, and a sold car can't be shown again from the cars page.
- **Rentals keep the car on the site.** Overlapping dates are refused with a message such as *"booked from Dec 18 to Dec 26 — available for booking from Dec 26"*; the return day is free for the next booking.
- **12-hour rule:** a car that is rented out, or whose renter picks it up within the next 12 hours, can't be bought until the booking ends.
- **Card data is never stored** — only the brand and the last 4 digits are kept; the card number and CVC go to the gateway only and are never sent back to the page.

> **Demo gateway.** [`DemoPaymentGateway`](Services/Payments/PaymentGateway.cs) checks cards like a real gateway (Luhn checksum, expiry, CVC) but moves no money, and accepts **only the test card `4242 4242 4242 4242`**. The rest of the app only knows the `IPaymentGateway` interface, so a real gateway can be plugged in from `Program.cs` without changing anything else.

---

## 🤖 AI Features

All AI features run **locally and for free** with [Ollama](https://ollama.com). If Ollama isn't running, the site keeps working: smart search falls back to its keyword rules and the chat explains what to start.

### AI shopping assistant — tool calling

Click **Ask AI** on any page: *"I need a family SUV for rent from Thursday to Sunday, around $70 a day"* — or in Arabic. The model never invents inventory; it calls C# functions and answers from their results:

| Tool | What it does |
|---|---|
| `search_cars` | Filters available cars by listing type, make, body type, fuel, gearbox, seats, **colour**, max price or max daily rate |
| `get_car_details` | Full specifications and description of one car (by id or by name) |
| `check_rental_availability` | Validates the dates, detects overlapping bookings and calculates the total — the same rules as the booking page |
| `get_inventory_overview` | Counts, brands, body types, fuel types and price ranges |

Guardrails for a small (3B) model: a topic filter (structured output), ready-made price texts the model copies, links checked against the cars the tools returned, and — when a colour isn't available — a reply written by the code itself, so the brand and colour are always the ones asked for.

### AI smart search — rules + AI + verification

> *"cheap automatic SUV to rent for the weekend"* → **To rent · SUV · Automatic · Cheapest first**
> *"أريد سيارة تويوتا لون أبيض"* → **Toyota · Colour: White** — and if nothing matches: *"Sorry, we don't have a red BMW right now"*

| Layer | What it does |
|---|---|
| **Rules** ([`SmartSearchRules.cs`](Services/SmartSearch/SmartSearchRules.cs), [`CarColors.cs`](Services/SmartSearch/CarColors.cs)) | Known English and Arabic words with no AI: brands, models, body types, fuel, gearbox, seats, colours and prices such as *"under 30k"* or *"بأقل من 30 ألف"* |
| **AI** ([`SmartSearch.cs`](Services/SmartSearch/SmartSearch.cs)) | The model fills a JSON form listing each filter with the **exact words it comes from** |
| **Verification** | An AI filter is kept only if its evidence really appears in the sentence and isn't a generic word |

### AI tools for admins

- **✍️ Write with AI** — a listing description in a chosen style, **fact-checked** in code (every number must come from the form, no invented equipment), rewritten up to 3 times.
- **📈 Suggest prices** — a **k-nearest-neighbours** model over the inventory ([`PriceEstimator`](Services/AdminAi/PriceEstimator.cs)), with a range, the comparable cars and a confidence level. No language model involved.
- **📷 Auto-fill from photo** — a vision model recognises make, model, year, body type, colour and seats; every value is validated, and filled fields can be undone in one click.

### Setup (free, local)

```bash
# 1. Install Ollama from https://ollama.com/download
# 2. Download the models once
ollama pull qwen2.5:3b      # assistant, smart search, descriptions (~1.9 GB)
ollama pull qwen2.5vl:3b    # optional: auto-fill from photo (~3.2 GB)
```

> 💡 On a stronger machine, `ollama pull qwen2.5:7b` and set `"Ollama": { "Model": "qwen2.5:7b" }` for more accurate answers.
>
> This .NET 7 version uses Ollama only. The optional Claude engine of the earlier .NET 9 version isn't included, because the Anthropic SDK requires a newer .NET runtime.

---

## 🧰 Tech Stack

| Layer | Technology |
|---|---|
| Framework | ASP.NET Core MVC on **.NET 7** |
| Data access | Entity Framework Core 7 |
| Database | SQLite — created automatically, new tables added on start-up without losing data |
| Authentication | ASP.NET Core Identity with roles (`Admin`, `Customer`) |
| Payments | Authorize / capture / void / refund behind `IPaymentGateway` (demo gateway included) |
| AI | Local **Qwen 2.5** (text) and **Qwen 2.5-VL** (vision) via Ollama; KNN price model in C# |
| Front end | Razor views, Bootstrap 5.3 (with RTL), Bootstrap Icons, jQuery Validation, Poppins & Cairo fonts — all served locally |
| Architecture | MVC with an **Admin Area**, workflow services, view components, server- and client-side validation, anti-forgery on every form |

---

## 🚀 Getting Started

### Prerequisites

- [.NET 7 SDK](https://dotnet.microsoft.com/download/dotnet/7.0) — or a newer SDK with the **.NET 7 runtime** installed
- *(Optional)* Visual Studio 2022 (17.4 or later) with the **ASP.NET and web development** workload, or VS Code
- *(Optional)* [Ollama](https://ollama.com) for the AI features

> No database server is required — the app uses a local SQLite file.

### Run it

```bash
git clone https://github.com/Omar-Hassani/CarSellingAndRental.git
cd CarSellingAndRental
dotnet run
```

Open **http://localhost:5299** — or open `CarSellingAndRental.sln` in Visual Studio and press **F5** (**https://localhost:7225**).

### Ready-to-use demo data

The repository ships with a demo database ([`Data/carhub-demo.db`](Data/carhub-demo.db)) and all car photos, so the site is populated the moment it starts. On the first run it is copied to `carhub.db` (git-ignored). It contains:

- **40 cars** — sedans, SUVs, hatchbacks, coupés, pickups, vans and a convertible — with photos, prices and descriptions;
- the `Admin` and `Customer` roles and one demo administrator;
- no bookings, requests, messages or personal data.

> 💡 **Reset to the demo state:** stop the app and delete `carhub.db` (and `carhub.db-wal` / `carhub.db-shm`).

---

## 🔐 Demo Accounts & Test Card

| Role | Email | Password |
|---|---|---|
| **Administrator** | `admin@demo.com` | `Demo@123` |
| Customer | *Register with the **Get Started** button* | *(your choice)* |

| Test card (demo gateway) | Expiry | CVC |
|---|---|---|
| `4242 4242 4242 4242` | any future date, e.g. `12/30` | any 3 digits |

> ⚠️ Public demo credentials — change the administrator password before deploying anywhere public. Arabic digits (٤٢٤٢…) are accepted in the card form too.

---

## ⚙️ Configuration

Settings live in [`appsettings.json`](appsettings.json):

```json
{
  "ConnectionStrings": { "DefaultConnection": "Data Source=carhub.db" },
  "Ollama": {
    "BaseUrl": "http://localhost:11434/",
    "Model": "qwen2.5:3b",
    "VisionModel": "qwen2.5vl:3b",
    "NumGpu": 0
  },
  "SeedAdmin": { "Email": "admin@demo.com", "Password": "Demo@123" }
}
```

| Setting | Description |
|---|---|
| `ConnectionStrings:DefaultConnection` | The working SQLite database; created from `Data/carhub-demo.db` if missing |
| `Ollama:Model` / `Ollama:VisionModel` | Text model (assistant, smart search, descriptions) and vision model (photo auto-fill) |
| `Ollama:NumGpu` | Layers to run on the GPU (`0` = CPU only); raise it on a machine with a CUDA GPU for much faster answers |
| `SeedAdmin:Email` / `SeedAdmin:Password` | Administrator created at start-up if it doesn't exist (an existing password is never changed) |

---

## 🗂️ Project Structure

```
CarSellingAndRental/
├── Areas/Admin/                  # Admin panel (Admin role): Dashboard, Cars, Rentals, Purchases,
│                                 # Users, Messages, Notifications, AI tools
├── Controllers/                  # Home, Cars (+ smart search), Rentals, Purchases, Notifications,
│                                 # Account, Assistant (AI chat API), Language
├── Data/
│   ├── ApplicationDbContext.cs   # EF Core context (Identity + domain tables)
│   ├── DbSeeder.cs               # Demo database, roles, admin and the 40 sample cars
│   ├── SchemaUpdater.cs          # Adds new tables to an existing database on start-up
│   └── carhub-demo.db            # Ready-made demo database
├── Models/                       # Car, Rental, PurchaseRequest, Payment / RentalPayment, Notification…
├── Services/
│   ├── Payments/                 # IPaymentGateway, DemoPaymentGateway, DepositService
│   ├── Purchases/                # PurchaseWorkflow: accept, decline, complete, 12-hour rule
│   ├── Rentals/                  # RentalWorkflow: overlap check, confirm, pick-up, refunds
│   ├── Notifications/            # NotificationService (bell; shown in each reader's language)
│   ├── Assistant/                # AI assistant: tools, Ollama engine, prompt
│   ├── SmartSearch/              # Smart search: rules, colours, AI, verification
│   └── AdminAi/                  # Photo recognition, fact-checked descriptions, KNN prices
├── ViewComponents/               # Notification bell
├── Views/                        # Razor views (shared receipt, card payment partial, …)
├── Resources/SharedResource.ar.resx  # Arabic translations (key = English text)
├── wwwroot/                      # CSS, JS, fonts, Bootstrap, car photos (all local)
├── docs/screenshots/             # Images used in this README
└── Program.cs                    # Service registration and request pipeline
```

---

## 🔍 How It Works

### Data model

```mermaid
erDiagram
    AspNetUsers ||--o{ Rentals : books
    AspNetUsers ||--o{ PurchaseRequests : sends
    AspNetUsers ||--o{ Notifications : receives
    Cars ||--o{ Rentals : "is booked in"
    Cars ||--o{ PurchaseRequests : "is requested in"
    PurchaseRequests ||--o| Payments : "deposit"
    Rentals ||--o| RentalPayments : "deposit"
    AspNetUsers }o--o{ AspNetRoles : "AspNetUserRoles"
```

- A **Car** is listed for **Sale**, **Rent** or **Both**, with an optional sale `Price` and `DailyRate`.
- A **Rental** goes *Pending → Confirmed → Completed* (picked up), or *Rejected / Cancelled*.
- A **PurchaseRequest** goes *Pending → Accepted → Completed*, or *Rejected / Withdrawn*.
- **Payments** and **RentalPayments** hold each deposit's amount, state, transaction id and the card's last 4 digits.
- **Notifications** store an English template plus its values, so each reader sees them in their own language. `ContactMessages` is standalone.

### Security

- Customer pages require sign-in; the admin area is protected with `[Authorize(Roles = "Admin")]`.
- Anti-forgery tokens on every form; customers can only open their own receipts.
- Uploaded images are checked by extension, size and file signature, and saved under random names.
- The assistant and smart search are rate-limited per visitor; notification links only accept site-local URLs.

---

## 🗄️ Switching to SQL Server

1. `dotnet add package Microsoft.EntityFrameworkCore.SqlServer --version 7.0.20`
2. In `Program.cs`, replace `UseSqlite(...)` with `UseSqlServer(...)`.
3. Update `DefaultConnection`, e.g. `Server=(localdb)\\MSSQLLocalDB;Database=CarHub;Trusted_Connection=True;TrustServerCertificate=True`.

The database is created at start-up with `EnsureCreated()`; for production, consider EF Core migrations.

---

## 🖼️ Image Credits

All photos are stored in the repository (`wwwroot/images/`), so nothing is loaded from other websites.

- Car photos come from **Wikimedia Commons** under free licenses (CC BY, CC BY-SA, CC0) and from **[Unsplash](https://unsplash.com/)** under the [Unsplash License](https://unsplash.com/license). Every photographer, license and source link is listed on the site's **Photo Credits** page (`/Home/Credits`).
- Unsplash photos are illustrative and may not show the exact model listed.
