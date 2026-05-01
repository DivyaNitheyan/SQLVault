# SQLVault 🔐

> A secure SQL Server backup, encryption, and data masking solution built with .NET 8.

SQLVault is an end-to-end toolkit for protecting sensitive SQL Server data. It automates encrypted database backups, provides a self-service web portal for authorized decryption, and includes a smart data-masking utility for creating safe, anonymized copies of production databases for use in development and testing environments.

---

## ✨ Features

- **🔒 Encrypted Backups** – AES-256 encryption with PBKDF2 key derivation (10,000 iterations) and per-backup random salt + IV.
- **🔑 Dynamic Key Management** – Automatically generates a unique encryption key for every backup and stores it under a Key ID for safe lookup.
- **🌐 Self-Service Decryption Portal** – A browser-based UI lets authorized users decrypt backups using either an uploaded key file, a Key ID, or a direct encryption key.
- **🧩 Chunked Decryption** – Handles large backup files (multi-GB) by streaming and chunking, so memory stays low.
- **🛡️ Smart Data Masker** – Discovers sensitive columns (emails, phones, SSNs, names, etc.) and creates a fully masked clone of a database without ever touching the original.
- **🧮 Integrity Verification** – SHA-256 hash generated for every backup so tampering can be detected.
- **☁️ Pluggable Storage** – Local-first storage with a hook for cloud providers (Azure Blob / AWS S3).
- **📡 REST API** – Clean ASP.NET Core API with Swagger/OpenAPI documentation.

---

## 🏗️ Architecture

SQLVault is a multi-project .NET 8 solution:

| Project | Type | Purpose |
| --- | --- | --- |
| `SQLVault.API` | ASP.NET Core Web API | Hosts the decryption REST endpoints and the self-service web portal. |
| `SQLVault.Agent` | Console App | Runs scheduled encrypted backups against configured SQL Server instances. |
| `SQLVault.Masker` | Console App | Interactive tool that discovers sensitive columns and creates a masked clone of a database. |
| `SQLVault.Models` | Class Library | Shared DTOs, configuration objects, and backup-related entities. |
| `SQLVault.Masker.Models` | Class Library | Entities specific to the data-masking workflow (rules, jobs, custom patterns). |

```
┌──────────────────┐       ┌──────────────────┐       ┌──────────────────┐
│  SQLVault.Agent  │──────▶│  Encrypted .bak  │──────▶│  Local / Cloud   │
│ (scheduled job)  │       │ + key file (.key)│       │     Storage      │
└──────────────────┘       └──────────────────┘       └──────────────────┘
                                                                │
                                                                ▼
┌──────────────────┐       ┌──────────────────┐       ┌──────────────────┐
│   End User /     │──────▶│   SQLVault.API   │◀──────│  Key Vault /     │
│  Web Portal UI   │       │ (Decryption REST)│       │  Local Keystore  │
└──────────────────┘       └──────────────────┘       └──────────────────┘

┌──────────────────┐       ┌──────────────────┐       ┌──────────────────┐
│ SQLVault.Masker  │──────▶│  Discover PII    │──────▶│  *_Masked_* DB   │
│  (interactive)   │       │  columns + rules │       │ (safe clone)     │
└──────────────────┘       └──────────────────┘       └──────────────────┘
```

---

## 🛠️ Tech Stack

- **.NET 8** (C#)
- **ASP.NET Core Web API** with Swagger / Swashbuckle
- **Microsoft.Data.SqlClient** for SQL Server access
- **System.Security.Cryptography** (AES-256, SHA-256, PBKDF2)
- **Azure Pipelines** for CI

---

## 🚀 Getting Started

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server 2017+ (Developer / Express / Standard / Enterprise)
- Visual Studio 2022 or VS Code (optional but recommended)
- Windows OS recommended (the local-storage paths and Windows Authentication assume a Windows host)

### Clone the repository

```bash
git clone https://github.com/<your-username>/SQLVault.git
cd SQLVault
```

### Restore and build

```bash
dotnet restore
dotnet build --configuration Release
```

### Configuration

Before running, update the SQL Server name in two places to match your environment:

- `SQLVault.Agent/Program.cs` → `ServerName` and `DatabaseName`
- `SQLVault.Masker/Program.cs` → `serverName`

> 💡 In a future iteration these values should be moved to `appsettings.json` so no recompilation is needed.

The local-storage paths used for backups and keys are defined in `SQLVault.Agent/Services/CloudStorageService.cs`:
- Backups → `C:\SQLVaultStorage\backups\`
- Keys → `C:\SQLVaultStorage\keys\`

Make sure these folders exist (or that the agent has permission to create them).

---

## ▶️ Running the Components

### 1. Run the API + Self-Service Portal

```bash
cd SQLVault.API
dotnet run
```

- Swagger UI: `https://localhost:<port>/swagger`
- Self-service portal: `https://localhost:<port>/portal`

### 2. Run a backup with the Agent

```bash
cd SQLVault.Agent
dotnet run
```

The agent will:
1. Test the SQL connection.
2. Run a full backup of the configured database.
3. Generate a unique encryption key and Key ID.
4. Encrypt the backup with AES-256.
5. Store the encrypted file and key in local storage.

**Save the Key ID printed at the end – you'll need it to decrypt later.**

### 3. Mask a database with the Masker

```bash
cd SQLVault.Masker
dotnet run
```

The masker is fully interactive: it lists databases on the configured server, lets you pick one, scans for sensitive columns (email, phone, SSN, name, etc.), proposes masking rules, and creates a `<DatabaseName>_Masked_<timestamp>` copy. **The original database is never modified.**

---

## 📡 API Reference

| Method | Endpoint | Description |
| --- | --- | --- |
| `POST` | `/api/decrypt/decrypt-file` | Decrypt an uploaded backup using a Key ID, a key file, or a direct key. |
| `POST` | `/api/decrypt/decrypt-server-path` | Decrypt a backup that already lives on the server filesystem. |
| `POST` | `/api/decrypt/decrypt-chunked` | Stream-decrypt very large backup files in chunks. |
| `GET` | `/portal` | Self-service decryption web portal (HTML). |

Full request/response schemas are available in Swagger when the API is running.

---

## 🔧 Build and Test

```bash
# Build the whole solution
dotnet build SQLVault.sln --configuration Release

# Run any unit tests (placeholder until test projects are added)
dotnet test
```

The included `azure-pipelines.yml` runs the same flow on `main` and `feature/*` branches.

---

## 🔐 Security Notes

- AES-256 keys are derived from a per-backup password using `Rfc2898DeriveBytes` (PBKDF2, 10,000 iterations, 16-byte random salt).
- Each backup file embeds its salt and IV as the first 32 bytes – never reuse keys across backups.
- Keys are stored separately from backups so an attacker needs **both** to recover data.
- Always serve the API over HTTPS in production and restrict access to the `/portal` endpoint behind authentication (currently anonymous for ease of demo – **harden before production use**).
- Never commit real connection strings, encryption keys, or production server names to source control.

---

## 🗺️ Roadmap

- [ ] Externalize all configuration to `appsettings.json` / environment variables.
- [ ] Add authentication and authorization to the portal and API.
- [ ] Plug in real Azure Blob Storage / AWS S3 backends for off-site storage.
- [ ] Add unit and integration test projects.
- [ ] Add a job scheduler / Windows Service host for the Agent.
- [ ] Web UI for the Data Masker.

---

## 🤝 Contributing

Contributions are welcome! To contribute:

1. Fork the repository.
2. Create a feature branch: `git checkout -b feature/my-improvement`.
3. Commit your changes: `git commit -m "Add my improvement"`.
4. Push to the branch: `git push origin feature/my-improvement`.
5. Open a Pull Request.

Please make sure new code builds cleanly with `dotnet build` and follows the existing project structure.

---

## 📄 License

This project is currently unlicensed. If you intend to make it public on GitHub, consider adding an open-source license (MIT is a common, permissive choice). See [choosealicense.com](https://choosealicense.com/) for guidance.

---

## 👤 Author

Built by **[Your Name]** as part of an internship / learning project.

If this project helped you, please ⭐ the repository!
