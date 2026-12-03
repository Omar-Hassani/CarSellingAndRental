<div align="center">

# 🚗 CarHub — Car Selling & Rental Platform

**A full-stack web application for buying and renting cars, built with ASP.NET Core MVC (.NET 9).**

Customers browse a catalogue of cars, book rentals with live pricing, and send purchase offers.
Administrators manage the fleet, bookings, sales and messages from a dedicated dashboard.

![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet&logoColor=white)
![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core-MVC-512BD4?logo=dotnet&logoColor=white)
![Entity Framework Core](https://img.shields.io/badge/EF%20Core-9.0-6DB33F)
![SQLite](https://img.shields.io/badge/SQLite-003B57?logo=sqlite&logoColor=white)
![Bootstrap](https://img.shields.io/badge/Bootstrap-5.3-7952B3?logo=bootstrap&logoColor=white)

</div>

---

## 📑 Table of Contents

- [Screenshots](#-screenshots)
- [Features](#-features)
- [AI Assistant](#-ai-assistant)
- [AI Smart Search](#-ai-smart-search)
- [AI Tools for Admins](#️-ai-tools-for-admins)
- [Tech Stack](#-tech-stack)
- [Getting Started](#-getting-started)
- [Demo Accounts](#-demo-accounts)
- [Configuration](#-configuration)
- [Project Structure](#-project-structure)
- [How It Works](#-how-it-works)
- [Switching to SQL Server](#-switching-to-sql-server)
- [Image Credits](#-image-credits)

---

## 📸 Screenshots

| Home page | Car catalogue |
|:---:|:---:|
| ![Home page](docs/screenshots/home.png) | ![Car catalogue with filters](docs/screenshots/cars.png) |
| **Car details** | **Sign in** |
| ![Car details](docs/screenshots/car-details.png) | ![Sign in page](docs/screenshots/login.png) |
| **Admin dashboard** | **Admin — car management** |
| ![Admin dashboard](docs/screenshots/admin-dashboard.png) | ![Admin car management](docs/screenshots/admin-cars.png) |

---

## ✨ Features

### 👤 For customers

- **🤖 AI shopping assistant** — a chat on every page that understands Arabic and English, searches the real inventory, checks rental availability and calculates prices, then shows car cards with links to book or buy (see [AI Assistant](#-ai-assistant)).
- **✨ AI smart search** — describe the car you want in one sentence (English or Arabic) and the site applies the right filters (see [AI Smart Search](#-ai-smart-search)).
- **🛠️ AI tools for admins** — auto-fill car details from a photo (computer vision), write fact-checked listing descriptions and get sale-price / daily-rate suggestions from a k-nearest-neighbours model (see [AI Tools for Admins](#️-ai-tools-for-admins)).
- **Modern landing page** — hero search (buy or rent), featured cars, rental offers, live statistics and popular makes.
- **Car catalogue** — filter by listing type (buy / rent), make, body type, fuel, transmission and price range; sort by newest, price, year or mileage; paginated results.
- **Car details** — full specifications, sale price and/or daily rate, and similar-car suggestions.
- **Online rental booking**
  - Pick-up and return date selection with a **live total price** calculation.
  - Validation: no past dates, return after pick-up, maximum 90 days.
  - **Double-booking prevention** — dates already reserved for the car are rejected and listed on the booking page.
- **Purchase requests** — make an offer on any car for sale, with phone number and message.
- **Personal area** — *My Rentals* (cancel upcoming bookings), *My Purchases* (withdraw pending offers) and an editable profile.
- **Account system** — registration, sign-in with "remember me", lockout after repeated failed attempts.
- **Contact form** — messages are delivered to the admin inbox.
- **English and Arabic** — a language button in the navigation bar switches the whole site (and the admin panel) between English and Arabic, with a full right-to-left layout. The choice is remembered for a year; on the first visit the browser's language decides. Translations live in [`Resources/SharedResource.ar.resx`](Resources/SharedResource.ar.resx), with the English text as the key, and cover pages, form labels, validation and account errors, and the texts used by JavaScript.
- **Responsive design** — works on desktop, tablet and mobile.

### 🛠️ For administrators (`/Admin`)

- **Dashboard** — total and available cars, pending rentals and purchase requests, unread messages, rental and sales revenue, and the latest activity.
- **Car management** — add, edit and delete cars; upload a photo (JPG / JFIF / PNG / WEBP / GIF, up to 5 MB) or use an image URL; show or hide listings; mark cars as *featured* on the home page.
- **Rental management** — filter by status and move bookings through *Pending → Confirmed → Completed / Cancelled*; confirming a booking that overlaps another confirmed one is blocked.
- **Purchase management** — accept, reject or complete offers. Completing a sale automatically **hides the car** and **rejects all other pending offers** for it.
- **Users** — list of registered users with their roles.
- **Messages** — inbox for contact-form messages, with *mark as read*, *reply by email* and *delete*.

---

## 🤖 AI Assistant

Click **Ask AI** in the bottom-right corner of any page and describe what you need, for example:

> *"I need a family SUV for rent from Thursday to Sunday, around $70 a day"* — or in Arabic: *"أريد سيارة اقتصادية للإيجار لمدة أسبوع"*

The assistant answers with **real cars from the database**, checks that they're free on your dates, calculates the total price, and shows car cards with **Book now** / **Make an offer** links.

### How it works — tool calling (an AI agent)

The language model never invents inventory. It decides which of these C# functions to call, the app runs them against the database, and the model writes its answer from the results:

| Tool | What it does |
|---|---|
| `search_cars` | Filters available cars by listing type, make, body type, fuel, gearbox, seats, max price or max daily rate |
| `get_car_details` | Full specifications and description of one car (by id or by name) |
| `check_rental_availability` | Validates the dates, detects overlapping bookings and calculates the total — the same rules as the booking page (by id or by name) |
| `get_inventory_overview` | Counts, brands, body types, fuel types and price ranges of the whole inventory |

Code: [`Services/Assistant/`](Services/Assistant) (tools, engines, prompt) and [`Controllers/AssistantController.cs`](Controllers/AssistantController.cs).

### Making a small model reliable

A 3B model runs on an ordinary laptop but makes more mistakes than a large one, so the app adds guardrails in code instead of trusting the prompt alone:

- **Topic filter** — before answering, a quick classification call (Ollama *structured output* with a JSON schema: `cars` / `chat` / `unrelated`) declines unrelated requests such as poems or homework, in the customer's language.
- **Ready-made prices** — every car returned by a tool carries a `price_text` such as *"$58,900 (for sale only, not for rent)"*, which the model copies, so it can't invent a missing rental rate.
- **Cars by name** — tools accept `car_name` as well as `car_id`, so the model doesn't need to chain a search to find an id (and never guesses one).
- **Security** — anti-forgery token on every request, 40 messages per hour per visitor, 1,000-character messages, and only site-relative links are rendered in the chat.

### Engines

The engine is chosen by `Assistant:Provider` in `appsettings.json`:

| Provider | Model | Cost | Needs |
|---|---|---|---|
| **`Ollama`** *(default)* | Qwen 2.5 3B, running **locally** | Free | [Ollama](https://ollama.com) installed; works offline |
| `Anthropic` | Claude Opus 5.5 | Pay per use | An Anthropic API key |

### Setup — free local model (Ollama)

1. Install **Ollama** from [ollama.com/download](https://ollama.com/download) (Windows, macOS or Linux).
2. Download the model once (~1.9 GB):
   ```bash
   ollama pull qwen2.5:3b
   ```
3. *(Optional)* For **auto-fill from photo** in the admin panel, also download the vision model (~3.2 GB):
   ```bash
   ollama pull qwen2.5vl:3b
   ```
4. Run the site (`dotnet run` or F5). Ollama runs in the background automatically after installation.

> 💡 On a stronger machine (16 GB+ RAM or a GPU with 6 GB+), the larger model gives more accurate answers: `ollama pull qwen2.5:7b` and set `"Ollama": { "Model": "qwen2.5:7b" }` in `appsettings.json`.
>
> If Ollama isn't running, the site works normally and the chat shows a message explaining what to start.

### Setup — Claude (optional)

1. Create an API key at [platform.claude.com](https://platform.claude.com).
2. Store it with .NET User Secrets (it stays on your machine and is never committed):
   ```bash
   dotnet user-secrets set "Anthropic:ApiKey" "sk-ant-..."
   ```
3. Set `"Assistant": { "Provider": "Anthropic" }` in `appsettings.json`. Both the assistant and AI smart search then use Claude.

---

## ✨ AI Smart Search

On the home page and the **All Cars** page, shoppers can simply describe what they want, in English or Arabic:

> *"cheap automatic SUV to rent for the weekend"* → **To rent · SUV · Automatic · Cheapest first**
> *"سيارة عائلية كبيرة للإيجار بأقل من 120 دولار في اليوم"* → **To rent · 7+ seats · up to $120/day**

The sentence is turned into the normal filters of the Cars page, so results, paging, sorting and the filter form all keep working, and the page shows chips with what was understood.

### How it works — a hybrid of rules and AI

| Layer | What it does |
|---|---|
| **Rules** ([`SmartSearchRules.cs`](Services/SmartSearch/SmartSearchRules.cs)) | Recognises known English and Arabic words with no AI: brands (also in Arabic, e.g. تويوتا), model names, body types, fuel, gearbox, seats, and prices such as *"under 30k"* or *"بأقل من 30 ألف"*. Precise and instant. |
| **AI** ([`SmartSearch.cs`](Services/SmartSearch/SmartSearch.cs)) | The model fills a JSON form (*structured output*) listing each filter with the **exact words it comes from**. It covers phrasings the rules don't know, e.g. *"something for off-road adventures"* → SUV. |
| **Verification** | An AI filter is accepted only if its evidence really appears in the sentence, isn't a generic word ("car", "سيارة"), adds words the rules didn't already understand, and — for prices — contains a number. Brands, models and buy/rent come from the rules only. |

If the AI engine is offline, smart search still works with the rules alone and says so on the page.

---

## 🛠️ AI Tools for Admins

Three helpers on the **Add / Edit car** form of the admin panel:

### ✍️ Write with AI — listing descriptions

Fill in the car details, pick a style (**Professional**, **Friendly** or **Short**) and click **Write with AI**. The model writes the description from the form fields only, and then [`DescriptionRules`](Services/AdminAi/CarDescriptionWriter.cs) **fact-checks** it:

- every number in the text must come from the details (year, mileage, seats, or the model name such as *CX-5*);
- equipment and history claims that the form doesn't contain (sunroof, leather, navigation, warranty, "one owner", "accident-free"...) are rejected;
- if the check fails, the model gets its text back with the list of problems and rewrites it (up to 3 attempts). Any remaining issue is shown to the admin.

### 📈 Suggest prices — k-nearest neighbours (machine learning)

**Suggest prices** proposes a sale price and a daily rate with [`PriceEstimator`](Services/AdminAi/PriceEstimator.cs), a **KNN** algorithm that runs on the inventory — no language model involved:

1. Each car is compared on year, mileage, seats, body type, brand, model, fuel and gearbox, plus a **brand price level learned from the data** (each brand's median price ÷ the median of all cars), so a Kia isn't compared with a Porsche.
2. The 5 nearest cars are taken; their prices are adjusted for the difference in age (−8% a year for sale, −4% for rent) and mileage.
3. The suggestion is their weighted average (closer cars count more), shown with a range, the comparable cars and a **confidence** level. When the inventory has no really similar car, confidence is *Low* and the page says so.

One click on **Use** copies the suggestion into the price field.

### 📷 Auto-fill from photo — computer vision

Choose the car's photo and click **Auto-fill details from photo**. A vision model ([`PhotoAnalyzer`](Services/AdminAi/PhotoAnalyzer.cs)) recognises the **make, model, approximate year, body type, colour and typical seats** and fills them into the form; the filled fields are highlighted and can be undone with one click.

- The photo is resized in the browser (max 768 px) before upload, and the server accepts only real JPG/JFIF/PNG/WEBP/GIF data (checked by file signature), up to 5 MB.
- The answer is a JSON form (*structured output*) and every value is validated: years must be plausible, colours and body types come from fixed lists, and known brands are matched to the inventory's spelling.
- With a *low-confidence* answer only the general details (brand, body type, colour) are filled — a guessed model or year would mislead more than help.
- Only uploaded files or the site's own images are analysed; the server never downloads photos from other websites.

Setup (local, free): `ollama pull qwen2.5vl:3b` (~3.2 GB). The vision model is set by `"Ollama": { "VisionModel": "qwen2.5vl:3b" }`.

---

## 🧰 Tech Stack

| Layer | Technology |
|---|---|
| Framework | ASP.NET Core MVC on **.NET 9** |
| Data access | Entity Framework Core 9 |
| Database | SQLite (zero setup — created automatically) |
| Authentication | ASP.NET Core Identity with role-based authorization (`Admin`, `Customer`) |
| AI | Tool-calling assistant: local **Qwen 2.5** via [Ollama](https://ollama.com) (default) or **Claude** via the official [Anthropic C# SDK](https://www.nuget.org/packages/Anthropic) |
| Front end | Razor views, Bootstrap 5.3, Bootstrap Icons, jQuery Validation, Google Font *Poppins* |
| Architecture | MVC with an **Admin Area**, view models, server- and client-side validation, anti-forgery protection on all forms |

---

## 🚀 Getting Started

### Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- *(Optional)* [Visual Studio 2022](https://visualstudio.microsoft.com/) **17.12 or later** with the **ASP.NET and web development** workload, or VS Code

> No database server is required — the app uses a local SQLite file.

### Option 1 — Command line

```bash
git clone https://github.com/Omar-Hassani/CarSellingAndRental.git
cd CarSellingAndRental
dotnet run
```

Then open **http://localhost:5299** in your browser.

### Option 2 — Visual Studio 2022

1. Clone the repository (or download it as ZIP and extract it).
2. Open **`CarSellingAndRental.sln`**.
3. Press **F5** (or click the green ▶ button). The site opens at **https://localhost:7225**.
4. If prompted, accept the ASP.NET Core development HTTPS certificate.

### First run — ready-to-use demo data

The repository ships with a **ready-made demo database** ([`Data/carhub-demo.db`](Data/carhub-demo.db)) and all car photos ([`wwwroot/images/cars/`](wwwroot/images/cars)), so the site is fully populated the moment you run it — no setup, no internet connection needed for the car images.

On the first start the application copies `Data/carhub-demo.db` to `carhub.db` in the project folder and uses it as the working database. The demo database contains:

- **36 cars** — sedans, SUVs, hatchbacks, coupés, pickups, vans and a convertible — with photos, prices, specifications and descriptions.
- The **`Admin`** and **`Customer`** roles.
- One **demo administrator account** (see [Demo Accounts](#-demo-accounts)).
- No rentals, purchase requests, messages or personal data.

> 💡 **Reset to the demo state:** stop the app and delete `carhub.db` (and any `carhub.db-wal` / `carhub.db-shm` files). A fresh copy of the demo database is created on the next run.
>
> The working database `carhub.db` is git-ignored, so accounts and bookings you create while testing are never committed.

---

## 🔐 Demo Accounts

| Role | Email | Password |
|---|---|---|
| **Administrator** | `admin@demo.com` | `Demo@123` |
| Customer | *Register a new account with the **Get Started** button* | *(your choice)* |

1. Click **Sign in** in the top-right corner.
2. Enter `admin@demo.com` / `Demo@123`.
3. You are redirected to the **Admin Dashboard** (`/Admin`). It is also available any time from the user menu → **Admin Panel**.

> ⚠️ These are public demo credentials. Change the administrator password before deploying the site anywhere public.

---

## ⚙️ Configuration

All settings live in [`appsettings.json`](appsettings.json):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=carhub.db"
  },
  "SeedAdmin": {
    "Email": "admin@demo.com",
    "Password": "Demo@123"
  }
}
```

| Setting | Description |
|---|---|
| `ConnectionStrings:DefaultConnection` | Location of the working SQLite database. If the file doesn't exist, it is created from `Data/carhub-demo.db`. |
| `SeedAdmin:Email` / `SeedAdmin:Password` | Administrator account guaranteed to exist at startup. If no account with this email exists, it is created with the `Admin` role. It does not change the password of an existing account. |

If you point `DefaultConnection` at a database without the demo file available, the app creates an empty schema and seeds the same 36 cars and the administrator from code ([`Data/DbSeeder.cs`](Data/DbSeeder.cs)).

Password policy for new accounts: at least 6 characters, including at least one digit and one lowercase letter.

---

## 🗂️ Project Structure

```
CarSellingAndRental/
├── Areas/
│   └── Admin/                  # Admin panel (requires the "Admin" role)
│       ├── Controllers/        # Dashboard, Cars, Rentals, Purchases, Users, Messages
│       └── Views/              # Admin views + _AdminLayout (sidebar layout)
├── Controllers/                # Home, Cars, Rentals, Purchases, Account, Assistant (AI chat API), Language
├── Data/
│   ├── ApplicationDbContext.cs # EF Core context (Identity + domain tables)
│   ├── DbSeeder.cs             # Demo-database copy, roles, admin and 36 sample cars
│   └── carhub-demo.db          # Ready-made demo database (36 cars + demo admin)
├── Helpers/
│   ├── DisplayHelpers.cs       # Enum display names, status badges, money formatting
│   ├── LocalizationHelpers.cs  # English / Arabic cultures, translated enums and dates
│   ├── ValidationLocalization.cs # Translated validation, model-binding and Identity messages
│   └── JsTranslations.cs       # Texts used by the JavaScript files
├── Resources/
│   └── SharedResource.ar.resx  # Arabic translations (key = English text)
├── Services/
│   ├── Assistant/              # AI assistant: tools, Ollama + Claude engines, shared prompt
│   ├── SmartSearch/            # AI smart search: rules + AI (structured output) + verification
│   └── AdminAi/                # Admin tools: photo recognition, fact-checked descriptions, KNN prices
├── Models/
│   ├── Car.cs                  # Car listing (sale, rent or both)
│   ├── Rental.cs               # Rental booking
│   ├── PurchaseRequest.cs      # Purchase offer
│   ├── ContactMessage.cs       # Contact-form message
│   ├── ApplicationUser.cs      # Identity user with full name
│   ├── Enums.cs                # Listing, fuel, transmission, body and status enums
│   └── ViewModels.cs           # Form and page view models
├── Views/                      # Razor views (Home, Cars, Rentals, Purchases, Account, Shared)
├── wwwroot/
│   ├── css/                    # site.css (public site) and admin.css (admin panel)
│   ├── js/site.js              # Live rental pricing, confirmations, form helpers
│   ├── js/assistant.js         # AI chat widget
│   └── images/cars/            # Photos of all 36 sample cars (bundled, no hotlinking)
├── docs/screenshots/           # Images used in this README
├── appsettings.json
├── Program.cs                  # Service registration and request pipeline
└── CarSellingAndRental.sln
```

---

## 🔍 How It Works

### Data model

```
ApplicationUser ──< Rental >── Car ──< PurchaseRequest >── ApplicationUser
                                       ContactMessage (standalone)
```

- A **Car** has a `ListingType` of **Sale**, **Rent** or **Both**, an optional sale `Price` and an optional `DailyRate`.
- A **Rental** stores the pick-up and return dates and the total price (`days × daily rate`), with status *Pending, Confirmed, Completed* or *Cancelled*.
- A **PurchaseRequest** stores the customer's offer and phone number, with status *Pending, Accepted, Rejected* or *Completed*.

### Booking rules

- A booking is rejected if its dates overlap another **Pending** or **Confirmed** booking for the same car.
- Customers can cancel their own Pending or Confirmed bookings **before** the pick-up date.
- Customers can withdraw purchase requests while they are still **Pending**, and can hold only one open request per car.

### Security

- Customer pages (`/Rentals`, `/Purchases`, `/Account/Profile`) require sign-in.
- The admin area is protected with `[Authorize(Roles = "Admin")]`; other users see an *Access denied* page.
- Every form uses anti-forgery tokens, and uploaded images are checked for type and size.

---

## 🗄️ Switching to SQL Server

1. Install the provider:
   ```bash
   dotnet add package Microsoft.EntityFrameworkCore.SqlServer --version 9.0.10
   ```
2. In `Program.cs`, replace `UseSqlite(...)` with `UseSqlServer(...)`.
3. Update `DefaultConnection` in `appsettings.json`, for example:
   ```
   Server=(localdb)\\MSSQLLocalDB;Database=CarHub;Trusted_Connection=True;TrustServerCertificate=True
   ```

The database is created at startup with `EnsureCreated()`. For production deployments, consider switching to EF Core migrations (`dotnet ef migrations add Initial`).

---

## 🖼️ Image Credits

All 36 car photos are stored in the repository under `wwwroot/images/cars/`.

- **24 photos** come from **Wikimedia Commons** under free licenses (CC BY, CC BY-SA, CC0). Each photographer, license and source link is listed on the site's **Photo Credits** page (`/Home/Credits`).
- **12 photos** come from **[Unsplash](https://unsplash.com/)** under the [Unsplash License](https://unsplash.com/license). They are illustrative and may not show the exact model listed.
- The large background images (home page hero, About page, sign-in page) are loaded from Unsplash at runtime.
