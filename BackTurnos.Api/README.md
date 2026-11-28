# API de turnos para peluquería

API ASP.NET Core .NET 10, EF Core y SQL Server. La zona horaria del local se configura con `Salon__TimeZone`; los turnos se almacenan en UTC y la disponibilidad/solicitud de reserva se interpreta en la hora local del salón.

## Estructura por capas

- `BackTurnos.Api`: endpoints HTTP, autenticación, Swagger y composición de dependencias.
- `BackTurnos.Application`: servicios de aplicación y reglas de negocio.
- `BackTurnos.Infrastructure`: EF Core, migraciones, SQL Server y envío SMTP.
- `BackTurnos.Tests`: pruebas de reglas y disponibilidad.

La solución se llama `BackTurnos.slnx`. Los nombres de las rutas HTTP se mantienen.

## Desarrollo local con Docker

1. Copiar `.env.example` a `.env` y sustituir `SA_PASSWORD`, `JWT_KEY` y las credenciales iniciales del dueño por valores propios. No versionar `.env`.
2. Desde esta carpeta ejecutar `docker compose up --build`. El Compose conserva el nombre anterior del proyecto para volver a usar el mismo volumen SQL local.
3. La API y SQL Server quedan en `http://localhost:8080` y `localhost:1433`. Se aplican migraciones al iniciar; SQL Server usa el volumen persistente `sqlserver-data`.
4. Abre Swagger UI en `http://localhost:8080/swagger`; salud en `http://localhost:8080/health`. Swagger permite ejecutar las rutas protegidas con el botón **Authorize**.

En desarrollo sin Docker, primero necesitas SQL Server instalado y ejecutándose, configurar las mismas variables de entorno y ejecutar `dotnet run --project BackTurnos.Api.csproj`. Una cuenta dueña solo se crea si todavía no existe una y están configuradas `Owner__Email`, `Owner__Password` (mínimo 12 caracteres) y `Owner__Name`. Nunca hay usuario/contraseña predeterminados.

## Email

Configurar `Email__SmtpHost`, `Email__SmtpPort`, `Email__SmtpUsername`, `Email__SmtpPassword`, `Email__From`, `Email__EnableSsl` y `Email__PublicBaseUrl` en el entorno de despliegue. Sin SMTP la reserva se conserva, la respuesta lleva `confirmationEmailSent: false` y el fallo se registra; no se afirma que el correo se envió. Definir `Cors__AllowedOrigins__0` (en Docker Compose, `FRONTEND_ORIGIN`) para habilitar el origen del frontend.

## Despliegue en Render

Crear un servicio Render de tipo Docker con raíz de contexto en el repositorio y Dockerfile `BackTurnos.Api/Dockerfile`. Render debe proporcionar `PORT`; ASP.NET Core escucha en ese puerto. Aprovisionar SQL Server gestionado/externo accesible desde Render y definir `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Salon__TimeZone` y las variables iniciales del dueño/SMTP en Environment. No exponer SQL Server a internet sin controles de red. Las migraciones se aplican al iniciar.

## Rutas principales

- `POST /api/auth/login` — iniciar sesión de dueño o empleado (JWT).
- `GET /api/public/services`, `GET /api/public/professionals` — consulta pública.
- `GET /api/public/availability?date=YYYY-MM-DD&serviceId=...&professionalId=...` — slots; `professionalId` es opcional para buscar cualquiera disponible.
- `POST /api/public/appointments` — reservar sin cuenta.
- `POST /api/public/appointments/{id}/cancel` y `/reschedule` — gestionar con el token enviado por correo (hasta 2 h antes).
- `GET /api/appointments`, `PATCH /api/appointments/{id}/status` — agenda/gestión autenticada; empleados solo acceden a su agenda.
- `GET/POST/DELETE /api/professionals`, `GET/PUT /api/professionals/{id}/schedule`, `GET/POST/DELETE /api/professionals/{id}/blocks` — gestión de equipo, horarios y bloqueos (operaciones del equipo solo dueño; agenda propia accesible al profesional).
- `GET/POST/PUT /api/services` — catálogo, escritura para dueño.
- `GET /health` — salud del proceso.

## Pruebas

Desde la carpeta del repositorio ejecutar `dotnet test BackTurnos.slnx`.

## Primera prueba en Swagger

1. Inicia los servicios siguiendo los pasos de Docker anteriores y espera a que la API indique que está escuchando.
2. En `http://localhost:8080/swagger`, prueba primero `GET /api/public/services` y `GET /api/public/professionals`.
3. Antes de reservar, crea un servicio y define los siete días de horario para el dueño/profesional usando la cuenta dueña inicial. Para eso inicia sesión en `POST /api/auth/login`, copia el campo `token`, pulsa **Authorize** y pega el token (sin escribir `Bearer `).
4. Consulta disponibilidad con la fecha local, el `serviceId` de un servicio y, si quieres, `professionalId`. Reserva con `POST /api/public/appointments` usando un horario devuelto por esa consulta.
5. Sin SMTP configurado la reserva se crea igual; Swagger mostrará `confirmationEmailSent: false`. Para cancelar o reprogramar necesitarás el token de gestión del email, por eso configura SMTP si vas a probar ese flujo.
