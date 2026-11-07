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
- **Responsive design** — works on desktop, tablet and mobile.

### 🛠️ For administrators (`/Admin`)

- **Dashboard** — total and available cars, pending rentals and purchase requests, unread messages, rental and sales revenue, and the latest activity.
- **Car management** — add, edit and delete cars; upload a photo (JPG / PNG / WEBP / GIF, up to 5 MB) or use an image URL; show or hide listings; mark cars as *featured* on the home page.
- **Rental management** — filter by status and move bookings through *Pending → Confirmed → Completed / Cancelled*; confirming a booking that overlaps another confirmed one is blocked.
- **Purchase management** — accept, reject or complete offers. Completing a sale automatically **hides the car** and **rejects all other pending offers** for it.
- **Users** — list of registered users with their roles.
- **Messages** — inbox for contact-form messages, with *mark as read*, *reply by email* and *delete*.

---

## 🧰 Tech Stack

| Layer | Technology |
|---|---|
| Framework | ASP.NET Core MVC on **.NET 9** |
| Data access | Entity Framework Core 9 |
| Database | SQLite (zero setup — created automatically) |
| Authentication | ASP.NET Core Identity with role-based authorization (`Admin`, `Customer`) |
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
├── Controllers/                # Home, Cars, Rentals, Purchases, Account
├── Data/
│   ├── ApplicationDbContext.cs # EF Core context (Identity + domain tables)
│   ├── DbSeeder.cs             # Demo-database copy, roles, admin and 36 sample cars
│   └── carhub-demo.db          # Ready-made demo database (36 cars + demo admin)
├── Helpers/
│   └── DisplayHelpers.cs       # Enum display names, status badges, money formatting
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
