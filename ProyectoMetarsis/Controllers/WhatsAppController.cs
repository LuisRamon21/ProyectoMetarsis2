using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ProyectoMetarsis.Data;
using ProyectoMetarsis.Models;
using ProyectoMetarsis.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Twilio;
using Twilio.AspNet.Core;
using Twilio.Exceptions;
using Twilio.Rest.Api.V2010.Account;
using Twilio.TwiML;

namespace ProyectoMetarsis.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class WhatsAppController : TwilioController
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _config;
        private readonly ILogger<WhatsAppController> _logger;
        private readonly string _llaveBlindIndex;

        public WhatsAppController(ApplicationDbContext context, IConfiguration config, ILogger<WhatsAppController> logger)
        {
            _context = context;
            _config = config;
            _logger = logger;
            _llaveBlindIndex = _config["Seguridad:LlaveBlindIndex"]
                ?? throw new InvalidOperationException("No se encontró 'Seguridad:LlaveBlindIndex' en la configuración.");
        }

        // [MÓDULO 1 - RECEPCIÓN DE SOLICITUDES] Webhook de entrada desde WhatsApp vía Twilio
        [HttpPost("recepcion")]
        [ValidateRequest]
        public async Task<TwiMLResult> RecibirMensaje([FromForm] IFormCollection formData)
        {
            var respuestaTwilio = new MessagingResponse();

            string cuerpoOriginalSeguro = formData["Body"].ToString();
            string cuerpoRecortado = cuerpoOriginalSeguro.Trim();
            string mensajeUsuario = cuerpoRecortado.ToLower();
            string telefonoRemitente = CriptografiaHelper.NormalizarTelefono(formData["From"].ToString()) ?? formData["From"].ToString().Trim();
            string? telefonoHash = CriptografiaHelper.GenerarBlindIndex(telefonoRemitente, _llaveBlindIndex);

            // [MÓDULO 6 - CHAT ANÓNIMO] Captura adjuntos multimedia iniciales (imágenes, audios, documentos)
            var mediaUrls = new List<Uri>();
            string mediaUrlStr = formData["MediaUrl0"].ToString();
            if (!string.IsNullOrEmpty(mediaUrlStr))
            {
                mediaUrls.Add(new Uri(mediaUrlStr));
            }

            // Determina si el remitente corresponde a un psicólogo registrado
            Profesional? esProfesional = null;
            if (!string.IsNullOrWhiteSpace(telefonoHash))
            {
                esProfesional = await _context.Profesionales
                    .FirstOrDefaultAsync(p => p.NumeroTelefonoHash == telefonoHash);
            }

            // =========================================================================
            // FLUJO 1: LÓGICA DE CONTROL PARA EL PROFESIONAL DE LA SALUD
            // =========================================================================
            if (esProfesional != null)
            {
                // [MÓDULO 5 - NOTIFICACIÓN AL PSICÓLOGO] Aceptación del caso y aviso automático al resto
                if (mensajeUsuario == "aceptar")
                {
                    var candidatos = await _context.Expedientes
                        .Where(e => e.Estatus == "Esperando asignación")
                        .ToListAsync();

                    var casoPendiente = candidatos
                        .OrderBy(e => e.Prioridad == "ALTA" ? 1 : (e.Prioridad == "MEDIA" ? 2 : 3))
                        .ThenBy(e => e.FechaHoraRecepcion)
                        .FirstOrDefault();

                    if (casoPendiente != null)
                    {
                        DateTime ahoraAsignacion = DateTime.UtcNow;
                        int filasAfectadas = await _context.Expedientes
                            .Where(e => e.Id == casoPendiente.Id && e.Estatus == "Esperando asignación")
                            .ExecuteUpdateAsync(setters => setters
                                .SetProperty(e => e.Estatus, "En atención")
                                .SetProperty(e => e.ProfesionalAsignadoId, esProfesional.Id)
                                .SetProperty(e => e.FechaInicioAtencion, ahoraAsignacion));

                        if (filasAfectadas == 0)
                        {
                            respuestaTwilio.Message("⏳ El caso ya fue asignado a otro profesional. Intenta nuevamente con *ACEPTAR* si hay otra solicitud pendiente.");
                        }
                        else
                        {
                            esProfesional.CargaTrabajo += 1;
                            await _context.SaveChangesAsync();

                            casoPendiente.Estatus = "En atención";
                            casoPendiente.ProfesionalAsignadoId = esProfesional.Id;
                            casoPendiente.FechaInicioAtencion = ahoraAsignacion;

                            string accountSid = _config["Twilio:AccountSid"] ?? string.Empty;
                            string authToken = _config["Twilio:AuthToken"] ?? string.Empty;
                            string twilioNumber = _config["Twilio:WhatsAppNumber"] ?? string.Empty;

                            if (!string.IsNullOrWhiteSpace(accountSid) && !string.IsNullOrWhiteSpace(authToken))
                            {
                                TwilioClient.Init(accountSid, authToken);

                                // [MÓDULO 5 - NOTIFICACIÓN AL PSICÓLOGO] Informa a los demás disponibles que el caso ya fue asignado
                                var otrosPsicologos = await _context.Profesionales
                                    .Where(p => p.EstaDisponible && p.Id != esProfesional.Id)
                                    .ToListAsync();

                                string mensajeYaAsignado =
                                    $"ℹ️ El caso de *{(casoPendiente.Categoria ?? "General")}* (Prioridad: *{(casoPendiente.Prioridad ?? "Media")}*) ya fue asignado a otro profesional.";

                                foreach (var otroPsico in otrosPsicologos)
                                {
                                    string? telefonoDestino = CriptografiaHelper.NormalizarTelefono(otroPsico.NumeroTelefono);
                                    if (string.IsNullOrWhiteSpace(telefonoDestino))
                                        continue;

                                    try
                                    {
                                        await MessageResource.CreateAsync(
                                            body: mensajeYaAsignado,
                                            from: new Twilio.Types.PhoneNumber(twilioNumber),
                                            to: new Twilio.Types.PhoneNumber(telefonoDestino)
                                        );
                                    }
                                    catch (TwilioException ex)
                                    {
                                        _logger.LogWarning(ex, "No se pudo enviar aviso de caso ya asignado a ProfesionalId: {ProfesionalId}", otroPsico.Id);
                                    }
                                }
                            }

                            respuestaTwilio.Message(
                                $"✅ *Has sido asignado al caso.*\n\n" +
                                $"📋 Categoría: {casoPendiente.Categoria}\n" +
                                $"🚨 Prioridad: {casoPendiente.Prioridad}\n\n" +
                                $"💬 Ya puedes enviarle mensajes al paciente.\n\n" +
                                $"🔴 Para terminar la sesión, escribe *FINALIZAR* (o *FINALIZAR* seguido de una breve nota del resultado)."
                            );
                        }
                    }
                    else
                    {
                        respuestaTwilio.Message("📭 No hay solicitudes pendientes en este momento.");
                    }
                }
                // [MÓDULO 5 - NOTIFICACIÓN AL PSICÓLOGO] Rechazo de solicitud
                else if (mensajeUsuario == "rechazar")
                {
                    respuestaTwilio.Message("❌ Has rechazado esta solicitud. El caso sigue pendiente para otros profesionales disponibles.");
                }
                // [MÓDULO 5 - NOTIFICACIÓN AL PSICÓLOGO] Marcar disponibilidad activa por WhatsApp
                else if (mensajeUsuario == "disponible")
                {
                    esProfesional.EstaDisponible = true;
                    respuestaTwilio.Message("🟢 Tu estado ahora es *DISPONIBLE*. Recibirás notificaciones de nuevas solicitudes acordes a tu perfil.");
                }
                // [MÓDULO 5 - NOTIFICACIÓN AL PSICÓLOGO] Marcar no disponible si no hay sesión activa
                else if (mensajeUsuario == "no disponible" || mensajeUsuario == "nodisponible")
                {
                    bool tieneCasoActivo = await _context.Expedientes
                        .AnyAsync(e => e.ProfesionalAsignadoId == esProfesional.Id && e.Estatus == "En atención");

                    if (tieneCasoActivo)
                    {
                        respuestaTwilio.Message("⚠️ Actualmente tienes un caso *En atención*. Primero escribe *FINALIZAR* para cerrar la sesión y luego cambia tu estado a *NO DISPONIBLE*.");
                    }
                    else
                    {
                        esProfesional.EstaDisponible = false;
                        respuestaTwilio.Message("🔴 Tu estado ahora es *NO DISPONIBLE*. No recibirás nuevas alertas de casos hasta que escribas *DISPONIBLE*.");
                    }
                }
                // [MÓDULO 7 - HISTORIAL Y EXPEDIENTE] Cierre de caso, cálculo de duración y registro de resultado
                else if (mensajeUsuario == "finalizar" || mensajeUsuario.StartsWith("finalizar "))
                {
                    var casoActivo = await _context.Expedientes
                        .FirstOrDefaultAsync(e => e.ProfesionalAsignadoId == esProfesional.Id && e.Estatus == "En atención");

                    if (casoActivo != null)
                    {
                        string detalleResultado = cuerpoRecortado.Length > "FINALIZAR".Length
                            ? cuerpoRecortado["FINALIZAR".Length..].Trim()
                            : string.Empty;

                        DateTime ahora = DateTime.UtcNow;
                        casoActivo.Estatus = "Finalizado";
                        casoActivo.FechaFinAtencion = ahora;
                        casoActivo.ResultadoCaso = string.IsNullOrWhiteSpace(detalleResultado)
                            ? "Atención concluida"
                            : detalleResultado;

                        if (casoActivo.FechaInicioAtencion.HasValue)
                        {
                            double minutos = (ahora - casoActivo.FechaInicioAtencion.Value).TotalMinutes;
                            casoActivo.DuracionMinutos = Math.Max(0, (int)Math.Round(minutos));
                        }
                        else
                        {
                            casoActivo.DuracionMinutos = 0;
                        }

                        if (esProfesional.CargaTrabajo > 0) esProfesional.CargaTrabajo -= 1;

                        string accountSid = _config["Twilio:AccountSid"] ?? string.Empty;
                        string authToken = _config["Twilio:AuthToken"] ?? string.Empty;
                        string twilioNumber = _config["Twilio:WhatsAppNumber"] ?? string.Empty;

                        if (!string.IsNullOrWhiteSpace(accountSid) && !string.IsNullOrWhiteSpace(authToken))
                        {
                            TwilioClient.Init(accountSid, authToken);

                            string? telefonoPaciente = CriptografiaHelper.NormalizarTelefono(casoActivo.NumeroTelefono);
                            if (!string.IsNullOrWhiteSpace(telefonoPaciente))
                            {
                                try
                                {
                                    await MessageResource.CreateAsync(
                                        body: "🌿 El profesional ha finalizado la sesión.\n\nEsperamos haberte sido de gran ayuda hoy. ¡Gracias por confiar en Metarsis! 💙",
                                        from: new Twilio.Types.PhoneNumber(twilioNumber),
                                        to: new Twilio.Types.PhoneNumber(telefonoPaciente)
                                    );
                                }
                                catch (TwilioException ex)
                                {
                                    _logger.LogError(ex, "Fallo al notificar finalización de sesión al paciente del ExpedienteId: {ExpedienteId}", casoActivo.Id);
                                }
                            }
                        }

                        respuestaTwilio.Message(
                            $"✅ Has cerrado el caso exitosamente.\n\n" +
                            $"⏱️ Duración: {casoActivo.DuracionMinutos} min\n" +
                            $"📝 Resultado: {casoActivo.ResultadoCaso}\n\n" +
                            $"Tu carga de trabajo ha disminuido. ¡Buen trabajo! 🧠"
                        );
                    }
                    else
                    {
                        respuestaTwilio.Message("⚠️ No tienes ningún caso activo para finalizar en este momento.");
                    }
                }
                else
                {
                    // [MÓDULO 6 - CHAT ANÓNIMO] y [MÓDULO 7 - HISTORIAL Y EXPEDIENTE]
                    // Proxy (Profesional -> Paciente): guarda mensaje en historial y reenvía sin exponer números
                    var casoActivo = await _context.Expedientes
                        .FirstOrDefaultAsync(e => e.ProfesionalAsignadoId == esProfesional.Id && e.Estatus == "En atención");

                    if (casoActivo != null)
                    {
                        var nuevoMensaje = new MensajeChat
                        {
                            ExpedienteId = casoActivo.Id,
                            Remitente = "Psicólogo",
                            Contenido = cuerpoOriginalSeguro,
                            FechaHora = DateTime.UtcNow
                        };
                        _context.MensajesChat.Add(nuevoMensaje);

                        string accountSid = _config["Twilio:AccountSid"] ?? string.Empty;
                        string authToken = _config["Twilio:AuthToken"] ?? string.Empty;
                        string twilioNumber = _config["Twilio:WhatsAppNumber"] ?? string.Empty;

                        if (!string.IsNullOrWhiteSpace(accountSid) && !string.IsNullOrWhiteSpace(authToken))
                        {
                            TwilioClient.Init(accountSid, authToken);

                            string? telefonoPacienteDestino = CriptografiaHelper.NormalizarTelefono(casoActivo.NumeroTelefono);
                            if (string.IsNullOrWhiteSpace(telefonoPacienteDestino))
                            {
                                respuestaTwilio.Message("No se pudo entregar el mensaje: el paciente no tiene un teléfono válido registrado.");
                            }
                            else
                            {
                                try
                                {
                                    await MessageResource.CreateAsync(
                                        body: cuerpoOriginalSeguro,
                                        mediaUrl: mediaUrls.Any() ? mediaUrls : null,
                                        from: new Twilio.Types.PhoneNumber(twilioNumber),
                                        to: new Twilio.Types.PhoneNumber(telefonoPacienteDestino)
                                    );
                                }
                                catch (TwilioException ex)
                                {
                                    _logger.LogError(ex, "Error al enrutar mensaje del profesional al paciente del ExpedienteId: {ExpedienteId}", casoActivo.Id);
                                    respuestaTwilio.Message("❌ Error de red: no se pudo entregar tu mensaje al paciente.");
                                }
                            }
                        }
                        else
                        {
                            _logger.LogError("Configuración de Twilio incompleta al intentar enviar mensaje del profesional.");
                            respuestaTwilio.Message("⚠️ No se pudo enviar el mensaje: falta configuración de Twilio.");
                        }
                    }
                    else
                    {
                        respuestaTwilio.Message("❓ Comando no reconocido o no tienes ningún caso en atención actualmente.");
                    }
                }

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException ex)
                {
                    _logger.LogError(ex, "Error al guardar el estado del ProfesionalId: {ProfesionalId}", esProfesional.Id);
                    respuestaTwilio.Message("⚠️ Ocurrió un problema interno al procesar tu instrucción.");
                }
            }
            // =========================================================================
            // FLUJO 2: LÓGICA DE CONTROL PARA EL PACIENTE (MÁQUINA DE ESTADOS)
            // =========================================================================
            else
            {
                Expediente? expedienteActual = null;
                if (!string.IsNullOrWhiteSpace(telefonoHash))
                {
                    expedienteActual = await _context.Expedientes
                        .FirstOrDefaultAsync(e => e.NumeroTelefonoHash == telefonoHash && e.Estatus != "Finalizado");
                }

                if (expedienteActual == null)
                {
                    // [MÓDULO 1 - RECEPCIÓN DE SOLICITUDES] Crea expediente temporal, registra metadatos y envía bienvenida
                    expedienteActual = new Expediente
                    {
                        NumeroTelefono = telefonoRemitente,
                        NumeroTelefonoHash = telefonoHash,
                        FechaHoraRecepcion = DateTime.UtcNow,
                        Estatus = "En_Triage",
                        PasoTriage = 1
                    };
                    _context.Expedientes.Add(expedienteActual);

                    try
                    {
                        await _context.SaveChangesAsync();
                        respuestaTwilio.Message(
                            "🧠 Hola, bienvenido a *Metarsis*.\n\n" +
                            "Antes de ponerte en contacto con uno de nuestros profesionales, necesito hacerte unas breves preguntas para brindarte la mejor atención posible 💙.\n\n" +
                            "1️⃣ ¿Qué está ocurriendo actualmente?"
                        );
                    }
                    catch (DbUpdateException ex)
                    {
                        _logger.LogError(ex, "Fallo al crear nuevo expediente en flujo de triaje.");
                        respuestaTwilio.Message("⚠️ Ocurrió un problema al iniciar tu solicitud. Intenta nuevamente en unos momentos.");
                    }
                }
                else if (expedienteActual.Estatus == "En_Triage")
                {
                    // [MÓDULO 2 - TRIAGE CONVERSACIONAL] Secuencia de las 5 preguntas de evaluación inicial
                    switch (expedienteActual.PasoTriage)
                    {
                        case 1:
                            expedienteActual.SituacionActual = cuerpoOriginalSeguro;
                            expedienteActual.PasoTriage = 2;
                            respuestaTwilio.Message("2️⃣ ¿Cuál es el principal motivo por el que buscas apoyo?\nResponde con el número de la opción:\n\n1. 😰 Ansiedad\n2. 😢 Tristeza\n3. 💔 Problemas de pareja\n4. 👨‍👩‍👧 Problemas familiares\n5. 💼 Estrés laboral\n6. 🚨 Violencia\n7. 🕊️ Duelo\n8. 🪞 Autoestima\n9. 📝 Otro");
                            break;

                        case 2:
                            string[] categorias = { "", "Ansiedad", "Tristeza", "Problemas de pareja", "Problemas familiares", "Estrés laboral", "Violencia", "Duelo", "Autoestima", "Otro" };
                            if (int.TryParse(mensajeUsuario, out int opcionCat) && opcionCat >= 1 && opcionCat <= 9)
                            {
                                expedienteActual.Categoria = categorias[opcionCat];
                                expedienteActual.PasoTriage = 3;
                                respuestaTwilio.Message("3️⃣ ¿Cómo te sientes en este momento?\nResponde con un número:\n\n1. 😞 Muy mal\n2. 🙁 Mal\n3. 😐 Regular\n4. 🙂 Bien");
                            }
                            else respuestaTwilio.Message("⚠️ Por favor, responde únicamente con un número del 1 al 9.");
                            break;

                        case 3:
                            string[] sentimientos = { "", "Muy mal", "Mal", "Regular", "Bien" };
                            if (int.TryParse(mensajeUsuario, out int opcionSent) && opcionSent >= 1 && opcionSent <= 4)
                            {
                                expedienteActual.SentimientoActual = sentimientos[opcionSent];
                                expedienteActual.PasoTriage = 4;
                                respuestaTwilio.Message("4️⃣ ¿Consideras que es una situación urgente? 🚨\n\nResponde *Sí* o *NO*");
                            }
                            else respuestaTwilio.Message("⚠️ Por favor, responde únicamente con un número del 1 al 4.");
                            break;

                        case 4:
                            expedienteActual.EsUrgente = mensajeUsuario.Contains("si") || mensajeUsuario.Contains("sí");
                            expedienteActual.PasoTriage = 5;
                            respuestaTwilio.Message("5️⃣ ¿Hay algo importante que el profesional deba saber antes de hablar contigo? 📝");
                            break;

                        case 5:
                            expedienteActual.ContextoAdicional = cuerpoOriginalSeguro;

                            // [MÓDULO 3 - CLASIFICACIÓN DEL CASO] Calcula prioridad y pasa el caso a espera de asignación
                            if (expedienteActual.EsUrgente || expedienteActual.SentimientoActual == "Muy mal")
                                expedienteActual.Prioridad = "ALTA";
                            else if (expedienteActual.SentimientoActual == "Mal")
                                expedienteActual.Prioridad = "MEDIA";
                            else
                                expedienteActual.Prioridad = "BAJA";

                            expedienteActual.Estatus = "Esperando asignación";
                            expedienteActual.PasoTriage = 6;

                            try
                            {
                                await _context.SaveChangesAsync();
                            }
                            catch (DbUpdateException ex)
                            {
                                _logger.LogError(ex, "Error al finalizar triaje para ExpedienteId: {ExpedienteId}", expedienteActual.Id);
                                respuestaTwilio.Message("⚠️ Ocurrió un problema al registrar tu caso. Intenta nuevamente.");
                                break;
                            }

                            // [MÓDULO 4 - COLA DE ESPERA Y ASIGNACIÓN] Busca psicólogos por disponibilidad, idioma, especialidad y carga
                            var psicologosDisponibles = await _context.Profesionales
                                .Where(p => p.EstaDisponible &&
                                            p.Idioma == "Español" &&
                                            p.Especialidad == expedienteActual.Categoria)
                                .OrderBy(p => p.CargaTrabajo)
                                .ToListAsync();

                            if (!psicologosDisponibles.Any())
                            {
                                psicologosDisponibles = await _context.Profesionales
                                    .Where(p => p.EstaDisponible)
                                    .OrderBy(p => p.CargaTrabajo)
                                    .ToListAsync();
                            }

                            // [MÓDULO 5 - NOTIFICACIÓN AL PSICÓLOGO] Envía alerta de nueva solicitud a candidatos
                            if (psicologosDisponibles.Any())
                            {
                                string accountSid = _config["Twilio:AccountSid"] ?? string.Empty;
                                string authToken = _config["Twilio:AuthToken"] ?? string.Empty;
                                string twilioNumber = _config["Twilio:WhatsAppNumber"] ?? string.Empty;

                                if (!string.IsNullOrWhiteSpace(accountSid) && !string.IsNullOrWhiteSpace(authToken))
                                {
                                    TwilioClient.Init(accountSid, authToken);
                                    string mensajeAlerta = $"🚨 *NUEVA SOLICITUD*\n\n📋 Motivo: {expedienteActual.Categoria}\n⚡ Prioridad: {expedienteActual.Prioridad}\n\nResponde:\n✅ *ACEPTAR*\no\n❌ *RECHAZAR*";

                                    foreach (var psico in psicologosDisponibles)
                                    {
                                        string? telefonoDestino = CriptografiaHelper.NormalizarTelefono(psico.NumeroTelefono);
                                        if (string.IsNullOrWhiteSpace(telefonoDestino))
                                            continue;

                                        try
                                        {
                                            await MessageResource.CreateAsync(
                                                body: mensajeAlerta,
                                                from: new Twilio.Types.PhoneNumber(twilioNumber),
                                                to: new Twilio.Types.PhoneNumber(telefonoDestino)
                                            );
                                        }
                                        catch (TwilioException ex)
                                        {
                                            _logger.LogWarning(ex, "Broadcast fallido para ProfesionalId: {ProfesionalId}", psico.Id);
                                        }
                                    }
                                }
                                else
                                {
                                    _logger.LogError("Configuración de Twilio incompleta al notificar profesionales.");
                                }
                            }

                            // [MÓDULO 4 - COLA DE ESPERA Y ASIGNACIÓN] Confirmación de búsqueda y tiempo estimado al paciente
                            respuestaTwilio.Message(
                                "✅ ¡Gracias por tus respuestas! Hemos registrado tu caso.\n\n" +
                                "Estamos buscando un profesional disponible para atenderte 🧑‍⚕️.\n\n" +
                                "⏱️ Tiempo estimado de espera: 3 minutos."
                            );
                            break;
                    }

                    if (expedienteActual.PasoTriage < 6)
                    {
                        try
                        {
                            await _context.SaveChangesAsync();
                        }
                        catch (DbUpdateException ex)
                        {
                            _logger.LogError(ex, "Error al actualizar triaje para ExpedienteId: {ExpedienteId}", expedienteActual.Id);
                            respuestaTwilio.Message("⚠️ Ocurrió un problema al guardar tu respuesta. Intenta nuevamente.");
                        }
                    }
                }
                // [MÓDULO 6 - CHAT ANÓNIMO] y [MÓDULO 7 - HISTORIAL Y EXPEDIENTE]
                // Proxy (Paciente -> Profesional): persiste mensaje y lo reenvía por WhatsApp sin revelar identidad
                else if (expedienteActual.Estatus == "En atención" && expedienteActual.ProfesionalAsignadoId != null)
                {
                    var psicologo = await _context.Profesionales.FindAsync(expedienteActual.ProfesionalAsignadoId);

                    if (psicologo != null)
                    {
                        var nuevoMensaje = new MensajeChat
                        {
                            ExpedienteId = expedienteActual.Id,
                            Remitente = "Paciente",
                            Contenido = cuerpoOriginalSeguro,
                            FechaHora = DateTime.UtcNow
                        };
                        _context.MensajesChat.Add(nuevoMensaje);

                        try
                        {
                            await _context.SaveChangesAsync();
                        }
                        catch (DbUpdateException ex)
                        {
                            _logger.LogError(ex, "Fallo al guardar mensaje de chat para ExpedienteId: {ExpedienteId}", expedienteActual.Id);
                        }

                        string accountSid = _config["Twilio:AccountSid"] ?? string.Empty;
                        string authToken = _config["Twilio:AuthToken"] ?? string.Empty;
                        string twilioNumber = _config["Twilio:WhatsAppNumber"] ?? string.Empty;

                        if (!string.IsNullOrWhiteSpace(accountSid) && !string.IsNullOrWhiteSpace(authToken))
                        {
                            TwilioClient.Init(accountSid, authToken);

                            string? telefonoPsicoDestino = CriptografiaHelper.NormalizarTelefono(psicologo.NumeroTelefono);
                            if (!string.IsNullOrWhiteSpace(telefonoPsicoDestino))
                            {
                                try
                                {
                                    await MessageResource.CreateAsync(
                                        body: cuerpoOriginalSeguro,
                                        mediaUrl: mediaUrls.Any() ? mediaUrls : null,
                                        from: new Twilio.Types.PhoneNumber(twilioNumber),
                                        to: new Twilio.Types.PhoneNumber(telefonoPsicoDestino)
                                    );
                                }
                                catch (TwilioException ex)
                                {
                                    _logger.LogError(ex, "Error al enrutar mensaje al ProfesionalId: {ProfesionalId}", psicologo.Id);
                                }
                            }
                            else
                            {
                                _logger.LogWarning("No se pudo enrutar mensaje al ProfesionalId: {ProfesionalId} porque no tiene telefono valido.", psicologo.Id);
                            }
                        }
                        else
                        {
                            _logger.LogError("Configuración de Twilio incompleta al enrutar mensaje del paciente.");
                        }
                    }
                }
                else if (expedienteActual.Estatus == "En atención" && expedienteActual.ProfesionalAsignadoId == null)
                {
                    respuestaTwilio.Message("Tu caso fue marcado en atención, pero aún no tiene un profesional asignado. Por favor espera un momento.");
                }
                else if (expedienteActual.Estatus == "Esperando asignación")
                {
                    respuestaTwilio.Message("Seguimos buscando un profesional disponible para atenderte. Por favor espera, en cuanto alguien acepte tu caso te avisaremos por este chat.");
                }
                else
                {
                    respuestaTwilio.Message("Recibimos tu mensaje. Si necesitas iniciar una nueva solicitud, escribe cualquier mensaje y con gusto te atendemos.");
                }
            }

            return TwiML(respuestaTwilio);
        }
    }
}
