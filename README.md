# 🏥 Madar Med

### A Modern Healthcare E-Commerce Platform

**Madar Med** is a web-based project built on the **nopCommerce** platform and powered by **ASP.NET Core and C#**. The project provides a foundation for developing a modern, scalable healthcare-oriented e-commerce solution, with a focus on maintainability, extensibility, and reliable deployment.

---

## 🚀 Project Overview

Madar Med is built using the .NET ecosystem and nopCommerce architecture, providing a flexible foundation for developing and managing an online healthcare commerce platform.

The project combines a structured application architecture with containerized deployment, allowing developers to build, configure, and run the application in a consistent environment.

## ✨ Key Highlights

- **Modern Backend:** Built using C# and ASP.NET Core.
- **nopCommerce Foundation:** Leverages the nopCommerce e-commerce platform.
- **Containerized Deployment:** Docker and Docker Compose support.
- **Database Flexibility:** Includes database configuration options for Microsoft SQL Server, MySQL, and PostgreSQL.
- **Scalable Architecture:** Organized around the nopCommerce solution structure.
- **Frontend Technologies:** HTML, CSS, and JavaScript.

## 🛠️ Technology Stack

| Technology           | Purpose                            |
| -------------------- | ---------------------------------- |
| C#                   | Backend development                |
| ASP.NET Core         | Web application framework          |
| .NET 10              | Runtime and SDK                    |
| nopCommerce          | E-commerce platform                |
| HTML5                | Page structure                     |
| CSS3                 | Styling                            |
| JavaScript           | Frontend functionality             |
| Docker               | Containerization                   |
| Docker Compose       | Service orchestration              |
| Microsoft SQL Server | Default database configuration     |
| MySQL                | Alternative database configuration |
| PostgreSQL           | Alternative database configuration |

## 🏗️ Project Architecture

The repository is organized around the nopCommerce solution:

```text
Madar-Med/
│
├── src/
│   ├── NopCommerce.sln
│   └── Presentation/
│       └── Nop.Web/
│
├── local-setup/
│
├── Dockerfile
├── docker-compose.yml
├── mysql-docker-compose.yml
├── postgresql-docker-compose.yml
├── global.json
├── .dockerignore
├── .gitignore
└── README.md
```

## ⚙️ Prerequisites

Before running the project, make sure you have:

- [Git](https://git-scm.com/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- .NET 10 SDK (if building locally without Docker)

## 📥 Installation & Setup

### 1. Clone the Repository

```bash
git clone https://github.com/Tariqbataineh/Madar-Med.git
```

### 2. Navigate to the Project

```bash
cd Madar-Med
```

### 3. Run with Docker

Build and start the application and its configured database:

```bash
docker compose up --build -d
```

### 4. Access the Application

Once the containers are running, open:

```text
http://localhost
```

### 5. Stop the Application

```bash
docker compose down
```

To stop the containers and remove their associated volumes:

```bash
docker compose down -v
```

**Note:** The default Docker Compose configuration uses Microsoft SQL Server. Separate Compose configurations are provided for MySQL and PostgreSQL.

## 🗄️ Database Configuration

The repository includes configurations for three database options:

- **Microsoft SQL Server:** Default Docker Compose configuration.
- **MySQL:** Alternative configuration.
- **PostgreSQL:** Alternative configuration.

Each database configuration can be selected according to the deployment requirements.

## 🔧 Local Development

To build the solution locally:

```bash
cd src
dotnet restore NopCommerce.sln
dotnet build NopCommerce.sln
```

For application-specific development and configuration, refer to the nopCommerce project structure and its documentation.

## 📌 Future Improvements

Potential areas for further development include:

- Enhancing the healthcare-oriented user experience.
- Expanding platform customization.
- Improving application performance.
- Strengthening security and configuration management.
- Adding automated testing and CI/CD workflows.

## 👨‍💻 Repository

**GitHub:** [Tariqbataineh/Madar-Med](https://github.com/Tariqbataineh/Madar-Med)

---

\<p align="center">   \<strong>Madar Med\</strong>\<br/>   Building a modern digital healthcare commerce experience. \</p>
