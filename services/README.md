# Microservices (future sprints)

Each folder will host an independent **.NET** service with its own database schema and Swagger surface. The **gateway-bff** routes `/api/...` to these services.

| Folder | Sprint (planned) | Responsibility |
|--------|------------------|----------------|
| `auth` | 1 | Register, login, tokens |
| `user` | 1 | Profiles |
| `retreat-catalog` | 3 | Retreats, destinations, therapies |
| `availability` | 4 | Dates, capacity, holds |
| `booking` | 5 | Reservations |
| `payment` | 6 | Checkout, webhooks |
| `notification` | 7 | Email/SMS |
| `vendor` | 8 | Vendor panel APIs |
| `admin` | 9 | Admin panel APIs (or BFF-only policies) |

**Sprint 0:** only `apps/gateway-bff` is implemented.
