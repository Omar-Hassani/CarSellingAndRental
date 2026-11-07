# CarHub – Car Selling & Rental (ASP.NET Core MVC, .NET 9)

## Run

```bash
cd CarSellingAndRental
dotnet run
```

The SQLite database (`carhub.db`) is created and seeded automatically on first start.
Delete `carhub.db` to reset all data.

**Admin login:** `admin@carhub.com` / `Admin@123` (change in `appsettings.json` → `SeedAdmin` before first run).

## Features

**Public / customers**
- Home page with search, featured cars for sale, rental cars, stats
- Browse cars with filters (buy/rent, make, body, fuel, transmission, price), sorting and paging
- Car details with specs, prices and similar cars
- Register / login / profile
- Book a rental: date validation, double-booking prevention, live price total
- Purchase request (make an offer) for cars on sale
- "My Rentals" (cancel upcoming bookings) and "My Purchases" (withdraw pending offers)
- Contact form

**Admin panel** (`/Admin`)
- Dashboard: KPIs, revenue, recent rentals and purchase requests
- Cars: add / edit / delete, image upload or URL, show/hide, featured flag
- Rentals: filter by status, confirm / complete / cancel (blocks overlapping confirmations)
- Purchase requests: accept / reject / complete (completing hides the car and rejects other offers)
- Users list and contact messages inbox

## Structure

```
Areas/Admin/        Admin controllers + views (role "Admin" required)
Controllers/        Home, Cars, Rentals, Purchases, Account
Data/               ApplicationDbContext, DbSeeder (roles, admin, sample cars)
Models/             Car, Rental, PurchaseRequest, ContactMessage, ApplicationUser, view models
Views/              Razor views; Shared/_Layout, _CarCard
wwwroot/css         site.css (public design), admin.css (admin panel)
```

## Switching to SQL Server

Install `Microsoft.EntityFrameworkCore.SqlServer`, replace `UseSqlite` with `UseSqlServer` in
`Program.cs` and update the connection string. The app uses `EnsureCreated`; for production
switch to EF Core migrations (`dotnet ef migrations add Initial`).

Sample car photos are hot-linked from Unsplash and are illustrative only.
