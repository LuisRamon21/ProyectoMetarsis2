# Metarsis - Agente Encubierto

**MVP de intermediación de apoyo psicológico a través de WhatsApp.**

Metarsis es una API backend desarrollada en C# con ASP.NET Core. Recibe solicitudes a través de Twilio, registra un formulario conversacional de evaluación inicial, organiza los expedientes pendientes y facilita el intercambio de mensajes entre la persona solicitante y un profesional registrado sin mostrar directamente sus números de teléfono entre sí.

> **Estado del proyecto:** MVP funcional probado localmente con el Sandbox de Twilio. El despliegue en la nube y las validaciones de preproducción están pendientes. No es un servicio de emergencias ni sustituye la atención profesional. Utilizar únicamente datos ficticios y participantes de prueba hasta completar la revisión de seguridad, privacidad y protocolos de atención.

## Contenido

- [Tecnologías](#tecnologías)
- [Arquitectura](#arquitectura)
- [Funcionamiento](#funcionamiento)
- [Estructura del proyecto](#estructura-del-proyecto)
- [Instalación local](#instalación-local)
- [Configuración de Twilio](#configuración-de-twilio)
- [Endpoints de la API](#endpoints-de-la-api)
- [Base de datos y migraciones](#base-de-datos-y-migraciones)
- [Seguridad y privacidad](#seguridad-y-privacidad)
- [Despliegue en la nube](#despliegue-en-la-nube)
- [Limitaciones y próximos pasos](#limitaciones-y-próximos-pasos)

## Tecnologías

| Componente | Tecnología |
| --- | --- |
| Lenguaje | C# |
| Framework | ASP.NET Core Web API (.NET 10) |
| ORM | Entity Framework Core 10 |
| Base de datos | Microsoft SQL Server |
| Mensajería | Twilio SDK 8.1.0 y WhatsApp |
| Documentación de API | OpenAPI (solo en Development) |
| Protección de datos | AES-256-CBC y Blind Index con HMAC-SHA256 |
| Control administrativo | API Key |

El proyecto no necesita un frontend independiente: WhatsApp es el canal de interacción.

## Arquitectura

Backend monolítico organizado por responsabilidades, con controladores REST y procesamiento de eventos mediante webhooks HTTP.

```mermaid
flowchart TD
    U[Participante de prueba] <-->|WhatsApp| T[Twilio]
    P[Profesional de prueba] <-->|WhatsApp| T
    T <-->|HTTPS / webhook / API| W[ASP.NET Core]
    A[Cliente administrativo] -->|REST / API Key| W
    W --> D[Entity Framework Core]
    D <-->|Persistencia| S[(SQL Server)]
    W -.-> K[Configuración y servicios de seguridad]
    D -.-> K
```

## Funcionamiento

1. Twilio envía los mensajes entrantes al webhook de Metarsis.
2. El backend valida la firma de la solicitud, normaliza el teléfono y distingue entre profesionales registrados y usuarios.
3. El formulario conversacional registra cinco respuestas y actualiza el estado del expediente.
4. Se determina una prioridad mediante reglas programadas. Esta clasificación es administrativa y no constituye una evaluación clínica validada.
5. Se buscan profesionales disponibles por especialidad e idioma, ordenados por su carga de trabajo; si no hay coincidencias, se consulta al conjunto de profesionales disponibles.
6. Un profesional puede aceptar un expediente pendiente. La selección considera primero la prioridad y luego la antigüedad.
7. Cuando existe una asignación activa, el backend registra y retransmite los mensajes.
8. El cierre registra el resultado, la hora de finalización y la duración.

### Estados del expediente

```mermaid
stateDiagram-v2
    [*] --> En_Triage
    En_Triage --> EsperandoAsignacion: Formulario completado
    EsperandoAsignacion --> EnAtencion: Asignación
    EnAtencion --> Finalizado: Cierre
```

Los valores almacenados son `En_Triage`, `Esperando asignación`, `En atención` y `Finalizado`.

### Comandos del profesional

| Comando | Comportamiento actual |
| --- | --- |
| `DISPONIBLE` | Marca al profesional como disponible. |
| `NO DISPONIBLE` | Cambia su disponibilidad si no tiene un expediente activo. |
| `ACEPTAR` | Selecciona un caso pendiente según prioridad y antigüedad e intenta asignarlo. |
| `RECHAZAR` | Confirma el rechazo, sin cambiar el estado del expediente pendiente. |
| `FINALIZAR [nota]` | Cierra el expediente activo y guarda una nota opcional y su duración. |

## Estructura del proyecto

```text
ProyectoMetarsis2/
├── ProyectoMetarsis.slnx
├── README.md
└── ProyectoMetarsis/
    ├── Controllers/
    │   ├── WhatsAppController.cs
    │   ├── ExpedienteController.cs
    │   └── ProfesionalesController.cs
    ├── Data/
    │   └── ApplicationDbContext.cs
    ├── Dtos/
    │   ├── CrearProfesionalDto.cs
    │   └── ActualizarDisponibilidadDto.cs
    ├── Models/
    │   ├── Expediente.cs
    │   ├── MensajeChat.cs
    │   └── Profesional.cs
    ├── Migrations/
    ├── Security/
    │   ├── CriptografiaHelper.cs
    │   └── RequiereAdminApiKeyAttribute.cs
    ├── Properties/
    │   └── launchSettings.json
    ├── Program.cs
    ├── ProyectoMetarsis.csproj
    ├── ProyectoMetarsis.http
    ├── appsettings.json
    └── appsettings.Development.json
```

| Archivo o carpeta | Responsabilidad |
| --- | --- |
| `Program.cs` | Registro de servicios, conexión SQL, validación de Twilio, pipeline HTTP e inicio de la API. |
| `WhatsAppController.cs` | Webhook, máquina de estados conversacional, notificaciones, asignaciones e historial. |
| `ExpedienteController.cs` | Consulta de expedientes pendientes y asignación administrativa. |
| `ProfesionalesController.cs` | Registro de profesionales y actualización de disponibilidad. |
| `ApplicationDbContext.cs` | Entidades, convertidores de cifrado, índices y relaciones SQL. |
| `Models/` | Clases que representan los datos persistidos. |
| `Dtos/` | Contratos y validaciones de entrada de la API. |
| `CriptografiaHelper.cs` | Cifrado, descifrado, generación del Blind Index y normalización telefónica. |
| `RequiereAdminApiKeyAttribute.cs` | Filtro de autorización administrativa. |
| `Migrations/` | Historial de cambios al esquema de la base de datos. |
| `ProyectoMetarsis.http` | Ejemplos de peticiones HTTP para pruebas administrativas. |

## Instalación local

### 1. Requisitos

- SDK de .NET 10.
- SQL Server o SQL Server Express.
- Git y una terminal (Visual Studio es opcional).
- Una configuración de prueba de Twilio WhatsApp con Sandbox.
- Un túnel HTTPS para recibir webhooks durante el desarrollo local.

### 2. Clonar y restaurar

```bash
git clone https://github.com/LuisRamon21/ProyectoMetarsis2.git
cd ProyectoMetarsis2/ProyectoMetarsis
dotnet restore
dotnet build
```

### 3. Configurar los secretos

La aplicación usa la configuración de ASP.NET Core. Durante el desarrollo, guarda los valores locales en User Secrets; no los subas a GitHub.

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "TU_CADENA_DE_CONEXION_LOCAL"
dotnet user-secrets set "Twilio:AccountSid" "TU_ACCOUNT_SID"
dotnet user-secrets set "Twilio:AuthToken" "TU_AUTH_TOKEN"
dotnet user-secrets set "Twilio:WhatsAppNumber" "whatsapp:+NUMERO_DE_PRUEBA"
dotnet user-secrets set "Seguridad:LlaveAES" "TU_CLAVE_AES_HEXADECIMAL_DE_64_CARACTERES"
dotnet user-secrets set "Seguridad:LlaveBlindIndex" "TU_CLAVE_BLIND_INDEX"
dotnet user-secrets set "Seguridad:AdminApiKey" "TU_CLAVE_ADMINISTRATIVA"
```

La cadena de conexión predeterminada de `appsettings.json` corresponde al equipo de desarrollo original. Sustitúyela mediante configuración local. Para generar claves independientes de prueba, puede utilizarse `openssl rand -hex 32` por separado para cada clave.

**Importante:** conserva las llaves AES y Blind Index de cualquier base de datos existente en un almacén seguro. Cambiarlas sin una migración controlada puede impedir recuperar o localizar registros.

### 4. Preparar la base de datos

Instala la herramienta de EF Core si aún no la tienes, procurando mantener la versión compatible con los paquetes del proyecto.

```bash
dotnet tool install --global dotnet-ef --version 10.0.13
dotnet ef database update -- --environment Development
```

Si ya tienes la herramienta, verifica su versión con `dotnet ef --version`. Para una base existente, realiza una copia de seguridad y revisa las migraciones antes de aplicarlas.

### 5. Ejecutar el backend

```bash
dotnet run --launch-profile http
```

El perfil local HTTP utiliza `http://localhost:5296`. El perfil HTTPS utiliza también el puerto 7236.

La especificación OpenAPI se encuentra en `/openapi/v1.json` cuando se ejecuta en Development. La ruta raíz no dispone de una página web.

## Configuración de Twilio

Para las pruebas locales, expón la API mediante un túnel HTTPS hacia el puerto 5296.

En la configuración del Sandbox, utiliza la URL pública del túnel en el webhook de mensajes entrantes:

```text
https://TU-DOMINIO/api/whatsapp/recepcion
```

Método HTTP: `POST`.

El webhook utiliza la validación de firmas de Twilio; no desactives esta protección para solucionar problemas de conexión. Comprueba los encabezados reenviados y que la URL utilizada durante la validación coincida con la URL pública de Twilio.

El Sandbox está destinado a pruebas. Su funcionamiento y sus límites no equivalen a la habilitación de un remitente para producción.

## Endpoints de la API

Los endpoints administrativos requieren el encabezado `X-Admin-Api-Key`. El webhook utiliza la validación de firma de Twilio en lugar de la clave administrativa.

| Método | Ruta | Descripción |
| --- | --- | --- |
| POST | `/api/whatsapp/recepcion` | Recibe mensajes de Twilio y devuelve TwiML. |
| GET | `/api/expediente/pendientes` | Consulta expedientes pendientes ordenados por prioridad y antigüedad. |
| PUT | `/api/expediente/tomar-caso/{id}?profesionalId={profesionalId}` | Asigna un expediente pendiente a un profesional registrado. |
| POST | `/api/profesionales` | Registra un profesional y verifica duplicados. |
| PATCH | `/api/profesionales/{id}/disponibilidad` | Actualiza la disponibilidad. |

### Ejemplo: registro de un profesional de prueba

```http
POST /api/profesionales
Content-Type: application/json
X-Admin-Api-Key: TU_CLAVE_ADMINISTRATIVA
```

```json
{
  "nombre": "Profesional de prueba",
  "numeroTelefono": "+NUMERO_DE_PRUEBA",
  "especialidad": "Ansiedad",
  "idioma": "Español",
  "estaDisponible": true
}
```

Sustituye el teléfono por un número de prueba autorizado, con código de país. El backend normaliza el número al formato de WhatsApp y calcula su Blind Index.

Dispones de más ejemplos en [ProyectoMetarsis.http](ProyectoMetarsis/ProyectoMetarsis.http). No guardes claves reales en ese archivo.

## Base de datos y migraciones

Las entidades principales son `Expediente`, `Profesional` y `MensajeChat`.

- Un profesional puede estar asociado a varios expedientes; un expediente puede existir sin asignación.
- Un expediente puede contener varios mensajes.
- El teléfono de los profesionales tiene un índice único filtrado sobre su Blind Index.
- Se han definido claves foráneas e índices para mejorar la integridad referencial y las consultas.

| Migración | Cambios |
| --- | --- |
| `InicialMetarsis` | Creación de tablas iniciales e índices. |
| `ImplementarBlindIndex` | Incorporación de columnas e índices para búsquedas por HMAC. |
| `AjustesIntegridadYBlindIndex` | Índice único filtrado, relaciones y reglas de eliminación. |

La migración de Blind Index agrega columnas, pero no rellena automáticamente todos los hashes de registros históricos. Valida los datos existentes antes de migrarlos. Los archivos Designer y el ModelSnapshot son generados por EF Core.

## Seguridad y privacidad

### Implementación actual

- Validación de firmas de Twilio en el webhook.
- API Key administrativa con comparación en tiempo constante.
- Cifrado AES-256-CBC para teléfonos, mensajes, situación actual y contexto adicional.
- Blind Index con HMAC-SHA256 para localizar teléfonos sin consultar el número en texto plano.
- Configuración externa de credenciales y llaves.
- Actualización condicionada del estado del expediente para reducir el riesgo de una doble asignación del mismo caso.

El sistema oculta los números telefónicos entre interlocutores en el flujo intermediado; esto **no significa anonimato absoluto ni cifrado de extremo a extremo**. El backend y los proveedores de mensajería procesan información. La categoría, el sentimiento y el resultado del caso no cuentan con cifrado a nivel de aplicación en la implementación actual. AES-CBC tampoco aporta por sí solo autenticación del contenido cifrado.

### Antes de utilizar información real

Completar una revisión técnica y profesional del manejo de datos sensibles, la autorización, el cifrado autenticado, la seguridad del proxy, la retención de información, las copias de seguridad y los protocolos de crisis y derivación. Evitar datos personales en registros, mensajes de diagnóstico y entornos de prueba.

## Despliegue en la nube

Alternativas propuestas para una instancia de preproducción con datos ficticios:

| Plataforma | Backend | Base de datos |
| --- | --- | --- |
| Microsoft Azure | Azure App Service con .NET 10 | Azure SQL Database |
| Railway | Servicio .NET 10 mediante Docker | SQL Server en contenedor con volumen persistente o Azure SQL externo |

Azure facilita mantener el proveedor SQL Server existente. Railway permite un despliegue basado en contenedores, aunque administrar SQL Server en un contenedor implica planificar recursos, persistencia, licencias, respaldos y conectividad segura.

El repositorio todavía no incorpora un Dockerfile ni un workflow de despliegue automatizado. Ambas arquitecturas son propuestas; no constituyen despliegues ya verificados.

### Variables de entorno

| Variable | Uso |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` para la configuración de servidor. |
| `ConnectionStrings__DefaultConnection` | Conexión a la base de datos remota. |
| `Twilio__AccountSid` | Identificador de cuenta. |
| `Twilio__AuthToken` | Token de Twilio. |
| `Twilio__WhatsAppNumber` | Remitente de WhatsApp. |
| `Seguridad__LlaveAES` | Clave de cifrado. |
| `Seguridad__LlaveBlindIndex` | Clave HMAC. |
| `Seguridad__AdminApiKey` | Clave de acceso administrativo. |

Utiliza el almacén de secretos de la plataforma. Configura HTTPS, aplica las migraciones al entorno de prueba y valida los webhooks firmados contra el dominio asignado. Mantén la base de datos y el acceso administrativo restringidos; no expongas SQL Server directamente a Internet.

Referencias de infraestructura:

- [Azure App Service](https://learn.microsoft.com/azure/app-service/)
- [Azure SQL Database](https://learn.microsoft.com/azure/azure-sql/database/)
- [Railway Docs](https://docs.railway.com/)
- [Twilio WhatsApp](https://www.twilio.com/docs/whatsapp)

## Limitaciones y próximos pasos

### Limitaciones del MVP

- El triaje utiliza reglas simples no validadas clínicamente y la interpretación de respuestas de urgencia todavía necesita revisión.
- La espera anunciada no está respaldada por una garantía de disponibilidad ni existe una reasignación diferida completa cuando no hay profesionales.
- La asignación condicionada protege una transición del expediente, pero quedan por validar la concurrencia de varios casos por profesional, la consistencia de la carga de trabajo y el aislamiento de conversaciones.
- El webhook no incorpora un mecanismo persistente de deduplicación basado en MessageSid.
- La seguridad de los encabezados reenviados, el cifrado autenticado y la autorización por roles requieren revisión antes de un entorno real.

### Hoja de ruta

- [x] Implementación del backend y persistencia con SQL Server.
- [x] Integración y pruebas funcionales locales en Sandbox, según las pruebas del equipo.
- [x] Incorporación de cifrado, Blind Index e integridad referencial.
- [ ] Despliegue de preproducción con datos ficticios.
- [ ] Pruebas automatizadas de integración, concurrencia y recuperación ante fallos.
- [ ] Monitoreo, gestión de secretos y restauración comprobada de respaldos.
- [ ] Validación de privacidad, seguridad y protocolos con profesionales cualificados antes de cualquier piloto real.
