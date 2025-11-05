# Staples Store Locator API

Simple API to find Staples stores near a Canadian postal code. Built with .NET 8.

## What it does

Give it a postal code, it returns up to 5 nearby Staples stores with their info (address, phone, hours, etc).

## How to run

```bash
dotnet run --project StaplesPostalCode/StaplesPostalCode.csproj
```

It will open at http://localhost:5101/swagger - the Swagger UI makes testing easier.

## Using the API

### Step 1: Login

You need a JWT token first. Call the login endpoint:

POST /api/auth/login

```json
{
  "username": "demo",
  "password": "demo"
}
```

Copy the token from the response.

### Step 2: Authorize

In Swagger, click the Authorize button (the lock icon) and paste your token. Do not add "Bearer" - Swagger does that automatically.

### Step 3: Search for stores

GET /api/stores?postalCode=M5G2C2

Try these postal codes:
- M5G2C2 (Toronto downtown - should return 5 stores)
- L1V7B1 (Pickering)
- K1A0B1 (Ottawa)

## Response example

```json
[
  {
    "storeNumber": "25",
    "fullAddress": "375 University Avenue, Toronto, ON, M5G 2J5",
    "phoneNumber": "416-598-4818",
    "specialities": ["Staples", "Store"],
    "primaryHours": {
      "days": {
        "Monday": [{"open": "08:00", "close": "19:00"}]
      }
    }
  }
]
```

## Features implemented

- Finds stores by postal code
- Returns store details (number, address, phone, specialties, hours)
- JWT authentication (bonus)
- In-memory caching for 1 hour (bonus)
- Rate limiting (60 requests/min)
- Input validation

## Technical notes

### Store deduplication
The Staples API returns multiple entries for the same store - like CA-25, CA-CP-25, CA-W-25 are all store #25 with different services (regular store, copy center, wireless). I merge these into one entry to avoid duplicates.

### Caching
Results are cached by postal code for 1 hour. Saves hitting their API repeatedly for the same searches.

### Validation
Checks if the postal code matches Canadian format (A1A1A1). Removes spaces and converts to uppercase before calling the API.

## Project structure

```
Controllers/
  - AuthController.cs    (login, generates JWT)
  - StoresController.cs  (main endpoint)
Services/
  - StaplesService.cs    (business logic, calls Staples API)
Models/
  - StoreDto.cs          (what we return)
  - LoginRequest.cs      (login model)
```

## Config

Check appsettings.json for settings. Demo user is username: demo, password: demo.

JWT secret is hardcoded for demo purposes - in real production you would use environment variables or Azure Key Vault.

## Dependencies

- Microsoft.AspNetCore.Authentication.JwtBearer
- Swashbuckle.AspNetCore (Swagger)

That is it. Pretty straightforward.
