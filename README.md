# Fuel Tracker

A .NET MAUI (.NET 10) app for Android and iOS that tracks fuel mileage and EV charging for any number of vehicles. No account. Data lives in a local SQLite database.

## Features

- Multiple vehicles, each with its own name, year, make, model, trim, VIN, plate, powertrain and units.
- Gas, diesel, hybrid, plug-in hybrid and electric. Plug-in hybrids log both fill-ups and charges.
- Per-vehicle stats: average, last, best and worst efficiency, spend, average price, cost per mile/km, and a trend chart.
- Service entries, starting with oil changes. A Maintenance card shows the last oil change and the distance and days since.
- History shows the days since the previous entry of the same type.
- Units: miles or km, US gallons, imperial gallons or liters. Shows mpg, mpg (UK), L/100 km, mi/kWh or kWh/100 km.
- Changing a vehicle's units offers to convert its existing entries.
- Export the database to a location the user picks (Files/iCloud Drive on iPhone, any document provider on Android). Import a backup to replace all data.

## How efficiency is measured

Full-tank method. Each full fill-up closes a stretch that started at the previous full fill-up. Partial fills in between add to that stretch. A fill-up marked "missed the last one" skips its stretch. Charges work the same way: "charged to my usual level" plays the role of a full tank.

The average is total distance over total quantity, not a mean of the per-stretch numbers.

## Project layout

| Path | What it is |
| --- | --- |
| `src/FuelTracker.Core` | Models, SQLite access, stats, unit formatting, number parsing. Plain `net10.0`. |
| `src/FuelTracker` | MAUI app: Shell, pages, view models, backup service. |
| `tests/FuelTracker.Core.Tests` | xUnit tests for the core library. |

## Build and run

```bash
dotnet test tests/FuelTracker.Core.Tests
```

```bash
dotnet build src/FuelTracker -f net10.0-android -t:Run
```

iOS needs a paired Mac (or Visual Studio's Hot Restart) to deploy. The bundle ID is `com.thescripters.fueltracker` and is set in `src/FuelTracker/FuelTracker.csproj`.

## Backups

The export file is a regular SQLite database (`FuelTracker-backup-YYYY-MM-DD.db`). Import checks that the file is a Fuel Tracker database and shows its counts before replacing anything. The previous database is kept beside the live one as `fueltracker.db3.before-import`.
