# Metarsis

Backend para brindar apoyo psicológico por WhatsApp. Recibe a la persona, le hace un triaje breve, avisa a los profesionales disponibles y retransmite la conversación sin que ninguna de las partes vea el número de la otra.

> **Aviso:** Metarsis no es un servicio de emergencias. 

## Cómo funciona

1. La persona escribe al número de WhatsApp.
2. El bot hace 5 preguntas: situación, motivo, estado de ánimo, urgencia y contexto adicional.
3. El caso recibe una prioridad:
   - **ALTA:** se marcó como urgente o la persona se siente "Muy mal".
   - **MEDIA:** se siente "Mal".
   - **BAJA:** los demás casos.
4. Se avisa a los profesionales disponibles de esa especialidad que hablen español. Si no hay ninguno, se avisa a todos los disponibles.
5. Un profesional acepta y chatea con la persona a través del bot.
6. El profesional cierra la sesión y se registran el resultado y la duración.

### Comandos del profesional (por WhatsApp)

| Comando | Acción |
|---|---|
| `DISPONIBLE` | Empieza a recibir solicitudes |
| `NO DISPONIBLE` | Deja de recibirlas (requiere no tener un caso activo) |
| `ACEPTAR` | Toma el caso pendiente más antiguo |
| `RECHAZAR` | Responde con una confirmación; no cambia el caso |
| `FINALIZAR [nota]` | Cierra el caso activo, con una nota opcional |

## Tecnologías

- .NET 10 y ASP.NET Core Web API
- Entity Framework Core 10 con SQL Server
- Twilio (WhatsApp)

## Instalación

Necesitas el SDK de .NET 10, SQL Server (o SQL Server Express), una cuenta de Twilio con WhatsApp (o su *Sandbox*) y un túnel HTTPS como ngrok para pruebas locales.

```bash
git clone https://github.com/LuisRamon21/ProyectoMetarsis.git
cd ProyectoMetarsis/ProyectoMetarsis
```

En `appsettings.json`, ajusta `ConnectionStrings:DefaultConnection` a tu servidor y `Twilio:WhatsAppNumber` a tu número.

Guarda los secretos fuera del repositorio:

```bash
dotnet user-secrets set "Twilio:AccountSid" "TU_ACCOUNT_SID"
dotnet user-secrets set "Twilio:AuthToken" "TU_AUTH_TOKEN"
dotnet user-secrets set "Seguridad:LlaveAES" "CLAVE_HEXADECIMAL_DE_64_CARACTERES"
dotnet user-secrets set "Seguridad:LlaveBlindIndex" "OTRA_CLAVE_ALEATORIA"
dotnet user-secrets set "Seguridad:AdminApiKey" "CLAVE_DE_ADMINISTRADOR"
```

Puedes generar cada clave con `openssl rand -hex 32`. Consérvalas: si cambias la llave AES no podrás leer los datos guardados, y si cambias la del *blind index* no se encontrarán los teléfonos registrados.

*User Secrets* solo se carga en `Development`. En producción usa variables de entorno (por ejemplo, `Seguridad__LlaveAES`).

Crea la base de datos y ejecuta:

```bash
dotnet tool install --global dotnet-ef
dotnet ef database update
dotnet run --launch-profile http
```

### Conectar Twilio

Abre un túnel HTTPS hacia `http://localhost:5296` y configura en Twilio este webhook (método `POST`):

```
https://TU_DOMINIO/api/whatsapp/recepcion
```

El webhook valida la firma de Twilio, así que las peticiones manuales sin firma se rechazan.

## API

Salvo el webhook, todos los endpoints requieren el encabezado `X-Admin-Api-Key`.

| Método | Ruta | Descripción |
|---|---|---|
| `GET` | `/api/expediente/pendientes` | Casos en espera, por prioridad y antigüedad |
| `PUT` | `/api/expediente/tomar-caso/{id}` | Marca un caso como "En atención" |
| `POST` | `/api/profesionales` | Registra un profesional |
| `PATCH` | `/api/profesionales/{id}/disponibilidad` | Cambia su disponibilidad |

Ejemplo de registro:

```json
{
  "nombre": "Nombre Apellido",
  "numeroTelefono": "whatsapp:+5210000000000",
  "especialidad": "Ansiedad",
  "idioma": "Español",
  "estaDisponible": true
}
```

El teléfono debe escribirse **tal como lo envía Twilio**, con el prefijo `whatsapp:`. De lo contrario, el bot tratará al profesional como paciente.

Especialidades que coinciden con el triaje: Ansiedad, Tristeza, Problemas de pareja, Problemas familiares, Estrés laboral, Violencia, Duelo, Autoestima y Otro.

## Seguridad y privacidad

- Se cifran con AES-256 los mensajes, los teléfonos, la situación actual y el contexto adicional.
- Los teléfonos se buscan mediante un *blind index* (HMAC-SHA256).
- La categoría, el estado de ánimo y el resultado del caso se guardan **sin cifrar**.

## Limitaciones conocidas

- La detección de urgencia busca "si" dentro del texto, por lo que puede marcar como urgente una respuesta negativa.
- `tomar-caso` no asigna un profesional, así que ese caso no puede continuar por WhatsApp.
- `ACEPTAR` no considera la prioridad ni impide tener varios casos activos.
- No hay control de concurrencia al aceptar un caso.
- Si no hay profesionales disponibles, no se vuelve a avisar más tarde, aunque a la persona se le indica una espera de 3 minutos.

## Estructura

```
ProyectoMetarsis/
├── Controllers/   Webhook de WhatsApp y API
├── Data/          Contexto de base de datos
├── Dtos/          Datos de entrada de la API
├── Migrations/    Migraciones de EF Core
├── Models/        Expediente, MensajeChat, Profesional
└── Security/      Cifrado y autenticación
```
