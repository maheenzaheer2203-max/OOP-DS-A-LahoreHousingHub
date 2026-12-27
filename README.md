# Lahore Housing Hub

CSC-103L Object Oriented Programming Lab, Data Science, Section A, UET Lahore.

## Project
C# .NET 8 Windows Forms property marketplace with buyer, seller, dealer and administrator roles. The default application uses local JSON persistence; a separate SQL Server mode uses the supplied schema and sample script. Listings and photo references are fictional classroom examples, not real offers.

## Prerequisites and run
Install the .NET 8 SDK and Windows Desktop Runtime on Windows. From the repository root:

```powershell
dotnet restore LahoreHousingHub.sln
dotnet build LahoreHousingHub.sln -c Release
dotnet run --project HousingHub -c Release
```

For first administrator registration configure the email sender once with an administrator-owned Gmail App Password. Credentials are protected locally using Windows; never add them to Git. Registration requires email OTP; sign-in uses password after verification. For an isolated, offline buyer demonstration:
```powershell
dotnet run --project HousingHub -c Release -- --teacher-buyer
```
The isolated account is presentation@housinghub.example, password Classroom@2026. No live account data is included.

For optional click-to-chat, set HOUSINGHUB_CONTACT_PHONE to an authorized international contact number before launch. Full map pins may require a separately configured Google Maps API key. Offline map fallback is available.

## SQL Server mode
Create a database named LahoreHousingHub in SQL Server Express. Run with:
```powershell
dotnet run --project HousingHub -c Release -p:OfflineDashboardGallery=false
```
Provide the local SQL Server connection in the application. The schema is HousingHub/Schema.sql; database/sample-data.sql seeds fictional listings after creating the initial administrator. This is a separate SQL-backed mode, not the default four-dashboard workspace.

## Tests
```powershell
dotnet run --project HousingHub.Checks -c Release
dotnet run --project HousingHub.Checks -c Release -- --actual-hub-check
```

Source: HousingHub/ contains UI and domain/storage classes; HousingHub.Checks/ contains checks. For imagery attribution, see HousingHub/Assets/PHOTO_CREDITS.md.
