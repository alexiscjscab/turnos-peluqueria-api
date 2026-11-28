# API de turnos para peluquería

API ASP.NET Core .NET 10, EF Core y SQL Server. La zona horaria del local se configura con `Salon__TimeZone`; los turnos se almacenan en UTC y la disponibilidad/solicitud de reserva se interpreta en la hora local del salón.

## Estructura por capas

- `BackTurnos.Api`: endpoints HTTP, autenticación, Swagger y composición de dependencias.
- `BackTurnos.Application`: servicios de aplicación y reglas de negocio.
- `BackTurnos.Infrastructure`: EF Core, migraciones, SQL Server y envío SMTP.
- `BackTurnos.Tests`: pruebas de reglas y disponibilidad.

La solución se llama `BackTurnos.slnx`. Los nombres de las rutas HTTP se mantienen.

## Desarrollo local con Docker

Abre PowerShell y primero cambia a la carpeta que contiene los archivos Compose. Desde la raíz del proyecto puedes escribir:

```powershell
cd .\BackTurnos.Api
```

Si abriste PowerShell en otra ubicación, usa la ruta completa de este equipo:

```powershell
cd "C:\Users\Usuario\Documents\Cursos-Proyectos\turnos-app\WebApplication1\BackTurnos.Api"
```

Comprueba que estás en la carpeta correcta con `Get-Location`; allí deben estar `docker-compose.yml` y `docker-compose.azure.yml`. Copia `.env.example` como `.env` y completa `SA_PASSWORD`, `JWT_KEY`, `OWNER_EMAIL` y `OWNER_PASSWORD`. No compartas ni subas `.env`; `.env.example` es solo una plantilla.

### Usar SQL Server local de Docker

Desde `BackTurnos.Api`, ejecuta:

```powershell
docker compose up --build
```

Esto inicia la API en `http://localhost:8080` y SQL Server local en `localhost:1433`. Los datos locales persisten en el volumen Docker `sqlserver-data`.

### Usar Azure SQL

Primero coloca la cadena de **ADO.NET (autenticación de SQL)** en `AZURE_SQL_CONNECTION_STRING` dentro de `BackTurnos.Api\.env`, en una sola línea y sin compartirla. Asegúrate de que el firewall de Azure permita conexiones desde tu IP pública. Desde la misma carpeta `BackTurnos.Api`, ejecuta:

```powershell
docker compose -f docker-compose.yml -f docker-compose.azure.yml up --build --no-deps api
```

Este comando usa Azure SQL en lugar del SQL local; no inicia el contenedor `db`. Una base Azure recién creada no contiene los datos de Docker local: son bases independientes y los datos no se copian entre ellas.

### Migraciones, Swagger y cambio de base

Al iniciar, la API ejecuta automáticamente las migraciones de EF Core sobre la base seleccionada. La primera conexión correcta crea las tablas de la migración existente. Si Azure rechaza la conexión, revisa el usuario/contraseña SQL, el nombre de la base y el firewall; no se aplicarán migraciones hasta que la conexión funcione.

Para cambiar de base, detén la ejecución actual con `Ctrl+C` y vuelve a ejecutar el comando de la otra sección. El comando normal usa SQL local; el comando con `docker-compose.azure.yml` usa Azure. **No uses `docker compose down -v`**, porque eliminaría el volumen y los datos locales.

Swagger está en `http://localhost:8080/swagger` y el endpoint de salud en `http://localhost:8080/health`. Usa **Authorize** en Swagger para enviar el JWT en las rutas protegidas.

El usuario dueño solo se crea si aún no existe y están configuradas `OWNER_EMAIL`, `OWNER_PASSWORD` (mínimo 12 caracteres) y `OWNER_NAME` en el primer inicio de la base. No hay credenciales predeterminadas. En ejecución sin Docker necesitas SQL Server, las variables de configuración y ejecutar `dotnet run` desde `BackTurnos.Api`.

## Email

Configurar `Email__SmtpHost`, `Email__SmtpPort`, `Email__SmtpUsername`, `Email__SmtpPassword`, `Email__From`, `Email__EnableSsl` y `Email__PublicBaseUrl` en el entorno de despliegue. Sin SMTP la reserva se conserva, la respuesta lleva `confirmationEmailSent: false` y el fallo se registra; no se afirma que el correo se envió. Definir `Cors__AllowedOrigins__0` (en Docker Compose, `FRONTEND_ORIGIN`) para habilitar el origen del frontend.

## Despliegue en Render

Crear un servicio Render de tipo **Web Service** con runtime Docker, raíz del repositorio (dejar **Root Directory** vacío) y Dockerfile `BackTurnos.Api/Dockerfile`. Render proporciona `PORT` y la API escucha en ese puerto. En el panel **Environment**, configurar como secretos las variables `ConnectionStrings__DefaultConnection` (cadena Azure SQL), `Jwt__Key` (secreto aleatorio de al menos 32 bytes), `Owner__Email`, `Owner__Password` y `Owner__Name`; configurar también `Salon__TimeZone` y `Cors__AllowedOrigins__0` según el entorno. No agregar la cadena de conexión al repositorio ni al Dockerfile.

Antes del primer deploy, permitir en el firewall de Azure la conexión desde Render según las direcciones de salida que Render documente para el servicio. Al iniciar el contenedor, EF Core aplica las migraciones a la base indicada por `ConnectionStrings__DefaultConnection`; confirma los logs y `/health` después del deploy. Los servicios gratuitos pueden suspenderse o tener límites y no se recomiendan para producción con reservas reales. El email es opcional: sin SMTP, la reserva se guarda pero la respuesta indica que no se envió confirmación.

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
