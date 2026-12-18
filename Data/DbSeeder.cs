using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Data;

public static class DbSeeder
{
    public const string AdminRole = "Admin";
    public const string CustomerRole = "Customer";

    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var env = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();

        CopyDemoDatabaseIfMissing(db, env);
        await db.Database.EnsureCreatedAsync();
        if (db.Database.IsSqlite()) await SchemaUpdater.AddMissingTablesAsync(db);

        foreach (var role in new[] { AdminRole, CustomerRole })
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        var adminEmail = config["SeedAdmin:Email"] ?? "admin@demo.com";
        var adminPassword = config["SeedAdmin:Password"] ?? "Demo@123";
        if (await userManager.FindByEmailAsync(adminEmail) is null)
        {
            var admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "Site Administrator",
                EmailConfirmed = true
            };
            var result = await userManager.CreateAsync(admin, adminPassword);
            if (result.Succeeded)
                await userManager.AddToRoleAsync(admin, AdminRole);
        }

        if (!await db.Cars.AnyAsync())
        {
            db.Cars.AddRange(SampleCars());
            await db.SaveChangesAsync();
        }
    }

    // The repository ships a ready-made demo database (cars + demo admin, no personal data).
    // On first run it becomes the working database; the working file itself is git-ignored.
    private static void CopyDemoDatabaseIfMissing(ApplicationDbContext db, IWebHostEnvironment env)
    {
        if (!db.Database.IsSqlite()) return;

        var demoPath = Path.Combine(env.ContentRootPath, "Data", "carhub-demo.db");
        var dbPath = Path.GetFullPath(new SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource);
        if (!File.Exists(dbPath) && File.Exists(demoPath))
            File.Copy(demoPath, dbPath);
    }

    private static IEnumerable<Car> SampleCars() =>
    new Car[] {
        new() { Make = "Toyota", Model = "Camry", Year = 2023, ListingType = ListingType.Both, Price = 27500, DailyRate = 55, Mileage = 12000, FuelType = FuelType.Hybrid, Transmission = TransmissionType.Automatic, BodyType = BodyType.Sedan, Seats = 5, Color = "Silver", IsFeatured = true,
            ImageUrl = "/images/cars/toyota-camry.jpg",
            Description = "Reliable and fuel-efficient hybrid sedan with adaptive cruise control, lane assist, Apple CarPlay and a spacious cabin. One owner, full service history." },
        new() { Make = "BMW", Model = "X5", Year = 2022, ListingType = ListingType.Sale, Price = 58900, Mileage = 24000, FuelType = FuelType.Diesel, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 7, Color = "Black", IsFeatured = true,
            ImageUrl = "/images/cars/bmw-x5.jpg",
            Description = "Luxury SUV with panoramic sunroof, leather interior, xDrive all-wheel drive and a premium Harman Kardon sound system." },
        new() { Make = "Mercedes-Benz", Model = "C-Class", Year = 2023, ListingType = ListingType.Both, Price = 46500, DailyRate = 95, Mileage = 8000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.Sedan, Seats = 5, Color = "White", IsFeatured = true,
            ImageUrl = "/images/cars/mercedes-benz-c-class.jpg",
            Description = "Elegant executive sedan featuring the MBUX infotainment system, ambient lighting and advanced driver assistance." },
        new() { Make = "Tesla", Model = "Model 3", Year = 2024, ListingType = ListingType.Both, Price = 39900, DailyRate = 85, Mileage = 3000, FuelType = FuelType.Electric, Transmission = TransmissionType.Automatic, BodyType = BodyType.Sedan, Seats = 5, Color = "Red", IsFeatured = true,
            ImageUrl = "/images/cars/tesla-model-3.jpg",
            Description = "All-electric sedan with 500 km range, Autopilot, over-the-air updates and access to the Supercharger network." },
        new() { Make = "Ford", Model = "Mustang GT", Year = 2021, ListingType = ListingType.Sale, Price = 38500, Mileage = 21000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Manual, BodyType = BodyType.Coupe, Seats = 4, Color = "Blue", IsFeatured = true,
            ImageUrl = "/images/cars/ford-mustang-gt.jpg",
            Description = "Iconic 5.0L V8 muscle car with a 6-speed manual gearbox, performance pack and active exhaust." },
        new() { Make = "Porsche", Model = "911 Carrera", Year = 2022, ListingType = ListingType.Sale, Price = 115000, Mileage = 9500, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.Coupe, Seats = 4, Color = "Grey", IsFeatured = true,
            ImageUrl = "/images/cars/porsche-911-carrera.jpg",
            Description = "The legendary sports car. Twin-turbo flat-six, PDK transmission, Sport Chrono package and carbon interior trim." },
        new() { Make = "Hyundai", Model = "Tucson", Year = 2023, ListingType = ListingType.Rent, DailyRate = 60, Mileage = 15000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 5, Color = "Silver",
            ImageUrl = "/images/cars/hyundai-tucson.jpg",
            Description = "Comfortable family SUV, perfect for road trips. Large boot, heated seats and a 10\" touchscreen." },
        new() { Make = "Kia", Model = "Picanto", Year = 2023, ListingType = ListingType.Rent, DailyRate = 30, Mileage = 18000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.Hatchback, Seats = 4, Color = "Grey",
            ImageUrl = "/images/cars/kia-picanto.jpg",
            Description = "Compact, economical city car. Easy to park and very low fuel consumption." },
        new() { Make = "Jeep", Model = "Wrangler", Year = 2022, ListingType = ListingType.Both, Price = 42000, DailyRate = 90, Mileage = 26000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 5, Color = "White",
            ImageUrl = "/images/cars/jeep-wrangler.jpg",
            Description = "Go anywhere 4x4 with removable roof, off-road tyres and rugged trail-rated capability." },
        new() { Make = "Toyota", Model = "Hilux", Year = 2021, ListingType = ListingType.Rent, DailyRate = 70, Mileage = 45000, FuelType = FuelType.Diesel, Transmission = TransmissionType.Manual, BodyType = BodyType.Pickup, Seats = 5, Color = "White",
            ImageUrl = "/images/cars/toyota-hilux.jpg",
            Description = "Tough double-cab pickup for work or adventure. 4WD, tow bar and a 1-tonne payload." },
        new() { Make = "Audi", Model = "A4", Year = 2020, ListingType = ListingType.Sale, Price = 26900, Mileage = 52000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.Sedan, Seats = 5, Color = "Red",
            ImageUrl = "/images/cars/audi-a4.jpg",
            Description = "Premium sedan with virtual cockpit, quattro drive, LED matrix headlights and a refined, quiet ride." },
        new() { Make = "Mercedes-Benz", Model = "V-Class", Year = 2022, ListingType = ListingType.Rent, DailyRate = 120, Mileage = 30000, FuelType = FuelType.Diesel, Transmission = TransmissionType.Automatic, BodyType = BodyType.Van, Seats = 8, Color = "Black",
            ImageUrl = "/images/cars/mercedes-benz-v-class.jpg",
            Description = "Spacious 8-seater luxury van, ideal for families, airport transfers and group trips." },
        new() { Make = "Honda", Model = "Civic", Year = 2023, ListingType = ListingType.Sale, Price = 26500, Mileage = 9000, FuelType = FuelType.Hybrid, Transmission = TransmissionType.Automatic, BodyType = BodyType.Sedan, Seats = 5, Color = "White",
            ImageUrl = "/images/cars/honda-civic.jpg",
            Description = "Sporty, efficient e:HEV hybrid with Honda Sensing safety suite, wireless CarPlay and a premium Bose sound system." },
        new() { Make = "Honda", Model = "CR-V", Year = 2024, ListingType = ListingType.Rent, DailyRate = 65, Mileage = 7000, FuelType = FuelType.Hybrid, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 5, Color = "White",
            ImageUrl = "/images/cars/honda-cr-v.jpg",
            Description = "Spacious hybrid family SUV with all-wheel drive, a huge boot and excellent fuel economy for long trips." },
        new() { Make = "Nissan", Model = "Altima", Year = 2024, ListingType = ListingType.Sale, Price = 25900, Mileage = 11000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.Sedan, Seats = 5, Color = "White",
            ImageUrl = "/images/cars/nissan-altima.jpg",
            Description = "Comfortable midsize sedan with ProPILOT Assist, Zero Gravity seats and a 12.3\" touchscreen." },
        new() { Make = "Nissan", Model = "Patrol", Year = 2018, ListingType = ListingType.Both, Price = 45000, DailyRate = 110, Mileage = 68000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 8, Color = "White",
            ImageUrl = "/images/cars/nissan-patrol.jpg",
            Description = "Legendary 5.6L V8 full-size 4x4. Eight seats, leather interior and serious off-road ability." },
        new() { Make = "Hyundai", Model = "Elantra", Year = 2023, ListingType = ListingType.Rent, DailyRate = 40, Mileage = 21000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.Sedan, Seats = 5, Color = "Silver",
            ImageUrl = "/images/cars/hyundai-elantra.jpg",
            Description = "Modern and economical compact sedan with digital cluster, lane keeping assist and smartphone integration." },
        new() { Make = "Hyundai", Model = "Santa Fe", Year = 2024, ListingType = ListingType.Both, Price = 38900, DailyRate = 75, Mileage = 6000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 7, Color = "Grey",
            ImageUrl = "/images/cars/hyundai-santa-fe.jpg",
            Description = "All-new boxy design with three rows of seats, panoramic roof and a very practical, airy cabin." },
        new() { Make = "Kia", Model = "Sportage", Year = 2025, ListingType = ListingType.Sale, Price = 31500, Mileage = 4000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 5, Color = "White",
            ImageUrl = "/images/cars/kia-sportage.jpg",
            Description = "Stylish compact SUV with curved dual screens, heated seats and a full suite of driver assistance features." },
        new() { Make = "Kia", Model = "Rio", Year = 2021, ListingType = ListingType.Rent, DailyRate = 32, Mileage = 34000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Manual, BodyType = BodyType.Hatchback, Seats = 5, Color = "Blue",
            ImageUrl = "/images/cars/kia-rio.jpg",
            Description = "Nimble, fuel-sipping hatchback that's perfect for the city. Easy to drive and park." },
        new() { Make = "Volkswagen", Model = "Golf", Year = 2021, ListingType = ListingType.Both, Price = 22900, DailyRate = 45, Mileage = 38000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Manual, BodyType = BodyType.Hatchback, Seats = 5, Color = "Silver",
            ImageUrl = "/images/cars/volkswagen-golf.jpg",
            Description = "The benchmark hatchback: refined, fun to drive and packed with tech including a digital cockpit." },
        new() { Make = "Volkswagen", Model = "Tiguan", Year = 2024, ListingType = ListingType.Sale, Price = 35900, Mileage = 5000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 5, Color = "White",
            ImageUrl = "/images/cars/volkswagen-tiguan.jpg",
            Description = "Latest-generation Tiguan with IQ.LIGHT LED headlights, massage seats and a large 15\" infotainment screen." },
        new() { Make = "Lexus", Model = "RX 500h", Year = 2023, ListingType = ListingType.Sale, Price = 62000, Mileage = 12000, FuelType = FuelType.Hybrid, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 5, Color = "White",
            ImageUrl = "/images/cars/lexus-rx.jpg",
            Description = "Luxury performance hybrid SUV with F SPORT styling, Mark Levinson audio and DIRECT4 all-wheel drive." },
        new() { Make = "Toyota", Model = "HiAce", Year = 2021, ListingType = ListingType.Rent, DailyRate = 95, Mileage = 52000, FuelType = FuelType.Diesel, Transmission = TransmissionType.Manual, BodyType = BodyType.Van, Seats = 12, Color = "Silver",
            ImageUrl = "/images/cars/toyota-hiace.jpg",
            Description = "12-seat passenger van ideal for groups, events and airport transfers. Reliable and easy to drive." },
        new() { Make = "Toyota", Model = "Land Cruiser 300", Year = 2022, ListingType = ListingType.Sale, Price = 89000, Mileage = 28000, FuelType = FuelType.Diesel, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 7, Color = "White",
            ImageUrl = "/images/cars/toyota-land-cruiser.jpg",
            Description = "The ultimate go-anywhere SUV. Twin-turbo V6 diesel, 10-speed automatic and luxury ZX trim." },
        new() { Make = "Toyota", Model = "Corolla", Year = 2022, ListingType = ListingType.Rent, DailyRate = 45, Mileage = 26000, FuelType = FuelType.Hybrid, Transmission = TransmissionType.Automatic, BodyType = BodyType.Hatchback, Seats = 5, Color = "White",
            ImageUrl = "/images/cars/toyota-corolla.jpg",
            Description = "Smooth, quiet and very economical hybrid hatchback with Toyota Safety Sense as standard." },
        new() { Make = "Toyota", Model = "Yaris", Year = 2021, ListingType = ListingType.Rent, DailyRate = 35, Mileage = 31000, FuelType = FuelType.Hybrid, Transmission = TransmissionType.Automatic, BodyType = BodyType.Hatchback, Seats = 5, Color = "Red",
            ImageUrl = "/images/cars/toyota-yaris.jpg",
            Description = "Award-winning small hybrid with outstanding fuel economy. Great for getting around town." },
        new() { Make = "Chevrolet", Model = "Tahoe", Year = 2022, ListingType = ListingType.Rent, DailyRate = 140, Mileage = 24000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 8, Color = "White",
            ImageUrl = "/images/cars/chevrolet-tahoe.jpg",
            Description = "Full-size 8-seater with RST styling, huge cargo space and a powerful 5.3L V8." },
        new() { Make = "Chevrolet", Model = "Camaro SS", Year = 2019, ListingType = ListingType.Both, Price = 33900, DailyRate = 95, Mileage = 41000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.Coupe, Seats = 4, Color = "White",
            ImageUrl = "/images/cars/chevrolet-camaro.jpg",
            Description = "6.2L V8 sports coupe with 455 hp, magnetic ride control and a thrilling exhaust note." },
        new() { Make = "Ford", Model = "F-150", Year = 2019, ListingType = ListingType.Both, Price = 34900, DailyRate = 85, Mileage = 59000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.Pickup, Seats = 5, Color = "Grey",
            ImageUrl = "/images/cars/ford-f-150.jpg",
            Description = "America's best-selling pickup in XLT crew cab trim. Tows up to 5 tonnes, 4x4 and tow package." },
        new() { Make = "Ford", Model = "Explorer", Year = 2021, ListingType = ListingType.Sale, Price = 36500, Mileage = 33000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 7, Color = "Grey",
            ImageUrl = "/images/cars/ford-explorer.jpg",
            Description = "Three-row family SUV with intelligent 4WD, 10.1\" touchscreen and B&O premium audio." },
        new() { Make = "Mazda", Model = "CX-5", Year = 2024, ListingType = ListingType.Both, Price = 29900, DailyRate = 60, Mileage = 8000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 5, Color = "Beige",
            ImageUrl = "/images/cars/mazda-cx-5.jpg",
            Description = "Elegant compact SUV with a premium-feeling interior, i-Activ AWD and sharp, engaging handling." },
        new() { Make = "Mazda", Model = "MX-5", Year = 2022, ListingType = ListingType.Both, Price = 29500, DailyRate = 80, Mileage = 14000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Manual, BodyType = BodyType.Convertible, Seats = 2, Color = "Red",
            ImageUrl = "/images/cars/mazda-mx-5.jpg",
            Description = "Lightweight two-seat roadster with a soft top and a slick 6-speed manual. Pure driving fun." },
        new() { Make = "Land Rover", Model = "Range Rover Sport", Year = 2017, ListingType = ListingType.Sale, Price = 39500, Mileage = 72000, FuelType = FuelType.Diesel, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 5, Color = "Burgundy",
            ImageUrl = "/images/cars/range-rover-sport.jpg",
            Description = "HSE trim with 3.0L diesel, Terrain Response, air suspension and Meridian sound system." },
        new() { Make = "Audi", Model = "Q7", Year = 2024, ListingType = ListingType.Sale, Price = 64900, Mileage = 10000, FuelType = FuelType.Diesel, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 7, Color = "Silver",
            ImageUrl = "/images/cars/audi-q7.jpg",
            Description = "Premium 7-seat SUV with quattro all-wheel drive, virtual cockpit plus and matrix LED headlights." },
        new() { Make = "BMW", Model = "3 Series", Year = 2023, ListingType = ListingType.Both, Price = 41500, DailyRate = 90, Mileage = 15000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.Sedan, Seats = 5, Color = "Grey",
            ImageUrl = "/images/cars/bmw-3-series.jpg",
            Description = "The definitive sports sedan. Curved display, M Sport package and superb rear-wheel-drive dynamics." },
        new() { Make = "Toyota", Model = "RAV4", Year = 2023, ListingType = ListingType.Both, Price = 33900, DailyRate = 70, Mileage = 14000, FuelType = FuelType.Hybrid, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 5, Color = "Grey",
            ImageUrl = "/images/cars/toyota-rav4.jpg",
            Description = "Plug-in hybrid SUV with all-wheel drive, up to 75 km of electric-only range and Toyota Safety Sense." },
        new() { Make = "Hyundai", Model = "Accent", Year = 2019, ListingType = ListingType.Rent, DailyRate = 30, Mileage = 48000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.Sedan, Seats = 5, Color = "Black",
            ImageUrl = "/images/cars/hyundai-accent.jpg",
            Description = "Economical compact sedan for city driving: low fuel use, easy parking and a roomy boot." },
        new() { Make = "Kia", Model = "Sorento", Year = 2021, ListingType = ListingType.Sale, Price = 29900, Mileage = 36000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 7, Color = "Red",
            ImageUrl = "/images/cars/kia-sorento.jpg",
            Description = "Seven-seat family SUV with a 10.25\" touchscreen, smart cruise control and a spacious third row." },
        new() { Make = "Toyota", Model = "Land Cruiser Prado", Year = 2025, ListingType = ListingType.Sale, Price = 72500, Mileage = 2000, FuelType = FuelType.Petrol, Transmission = TransmissionType.Automatic, BodyType = BodyType.SUV, Seats = 7, Color = "White",
            ImageUrl = "/images/cars/toyota-prado.jpg",
            Description = "New-generation Prado 250 with a 2.4 turbo engine, full-time 4WD and a rugged, modern design." }
    };
}
