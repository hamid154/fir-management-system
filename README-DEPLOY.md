# FIR Management System - Git + Vercel Deploy

Deploy-ready copy of v7 (professional build). The only code change vs v7 is
in `FIRManagementSystem/Program.cs`: `UseForwardedHeaders` was added, because
Vercel terminates TLS and proxies with `X-Forwarded-*` headers. Without it,
`UseHttpsRedirection` can redirect in a loop behind the proxy.

## Important facts (read first)

- Vercel has **no first-party .NET runtime**. The supported way to run this
  ASP.NET Core MVC app on Vercel is the **Docker container** route:
  `Dockerfile.vercel` at the project root. Vercel builds the image, stores it
  in Vercel Container Registry, and serves it as a Function on Fluid compute.
  The app listens on `$PORT` (fallback 8080).
- A Vercel container is **stateless**: it keeps nothing between requests.
  The demo runs on the InMemory database, so **all FIRs, users and officers
  vanish when the container restarts or redeploys** - the app simply starts
  again at 0 with only the admin account, 3 stations and 10 categories seeded.
  That is fine for a demo, but for permanent data attach an external SQL Server
  and set the two variables below.
- Docker is **not** installed on the build machine, so the image itself was
  **not** built or tested here. The project itself was verified:
  `dotnet build -c Release` = 0 warnings, 0 errors (with the proxy patch).

## Step 1 - Push to GitHub

1. On GitHub, create an empty repo, e.g. `fir-management-system` (no README,
   no .gitignore - this folder already has one).
2. From this folder:
   ```bash
   git init
   git add .
   git commit -m "FIR Management System v7 - Vercel container deploy"
   git branch -M main
   git remote add origin https://github.com/<your-username>/fir-management-system.git
   git push -u origin main
   ```
   Never put passwords or API keys in the repo. The admin password
   (`Admin@123`) is a demo seed - change it on first login.

## Step 2 - Deploy on Vercel

1. Log in to Vercel, click **Add New > Project**, import the GitHub repo.
2. Vercel detects the `Dockerfile.vercel` and selects the **Container**
   preset (if it picks another framework, change it to Container manually).
   Root directory: the repo root (this folder). No build command is needed -
   the Dockerfile does the build.
3. Deploy. Vercel prints a URL like `https://fir-management-system.vercel.app`.
4. Every `git push` after that rebuilds the image and gives a fresh preview URL.

## Step 3 - Permanent data (optional, for real use)

In Vercel Project Settings > Environment Variables, set:

| Variable | Value |
|---|---|
| `Database__UseSqlServer` | `true` |
| `ConnectionStrings__Default` | `Server=<your-sql-server>;Database=FIRManagementDB;User Id=<user>;Password=<password>;TrustServerCertificate=True` |

Then run the script `FIRManagementSystem/Database/FIRManagementDB.sql` once
against that SQL Server (Azure SQL, or any SQL Server reachable from the
internet). Without this, the app runs on InMemory and data resets on restart.

## Demo login (after deploy)

- Admin: `admin@fir.local` / `Admin@123` (forced password change on first login)
- Citizens register themselves; officers are created by the admin.
- Demo flow: register citizen > file complaint (CMP/2026/0001) > admin reviews >
  officer registers FIR (FIR/2026/0001) > assign officer > officer updates >
  citizen sees the update and downloads the receipt PDF.

## Files added for deploy (vs v7 zip)

- `Dockerfile.vercel` - multi-stage .NET 8 build, listens on `$PORT`
- `vercel.json` - routes all traffic to the `app` container service
- `.gitignore`, `.dockerignore` - keep bin/obj, evidence files and secrets out
- `FIRManagementSystem/Program.cs` - ForwardedHeaders middleware only
