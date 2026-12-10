# Templates

Copy-ready starters. Files use the `.template` suffix so they are **not compiled**; remove the suffix after copying.

| Token | Meaning | Example |
|---|---|---|
| `{{Feature}}` | Feature/module folder (PascalCase, plural) | `Products` |
| `{{Entity}}` | Aggregate/entity name (PascalCase) | `Product` |
| `{{entity}}` | Same, lower-case (keys, routes) | `product` |

| Folder | Produces | Copy to |
|---|---|---|
| `CqrsFeature/` | Command, Query, handlers, feature errors | `src/Monolith.Application/Features/{{Feature}}/` |
| `Endpoint/` | Controller + request DTO | `src/Monolith.Api/Controllers/` and `Contracts/Requests/` |
| `Notification/` | Template keys + message contract | `src/Monolith.Application/Features/{{Feature}}/Notifications/` |

Rules the templates encode: handlers return `Result`/`Result<T>`; no literals for codes/keys/routes; time via `IDateTimeProvider`; DTOs never expose Domain entities.
