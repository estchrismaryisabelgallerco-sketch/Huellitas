
using Huellitas.Data;
using Huellitas.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Huellitas.Controllers
{
    [Authorize(Roles = "Administrador,Veterinario")]
    public class ConsultasController : Controller
    {
        private readonly HuellitasContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public ConsultasController(
            HuellitasContext context,
            UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // ==========================================
        // 1. LISTAR CONSULTAS
        // ==========================================
        // Administrador y Veterinario pueden consultar
        // todas las consultas médicas.
        public async Task<IActionResult> Index()
        {
            if (User.IsInRole("Veterinario"))
            {
                var personalActual = await ObtenerPersonalUsuarioActualAsync();
                ViewBag.PersonalActualId = personalActual?.Id;
            }
            else
            {
                ViewBag.PersonalActualId = null;
            }

            var consultas = await _context.Consultas
                .Include(c => c.Mascota)
                    .ThenInclude(m => m!.Propietario)
                .Include(c => c.Cita)
                .Include(c => c.Personal)
                .OrderByDescending(c => c.FechaHora)
                .ToListAsync();

            return View(consultas);
        }

        // ==========================================
        // 2. REGISTRAR CONSULTA - GET
        // ==========================================
        [Authorize(Roles = "Veterinario")]
        public async Task<IActionResult> Create()
        {
            var personalActual = await ObtenerPersonalUsuarioActualAsync();

            if (personalActual == null ||
                personalActual.EstadoLaboral != "Activo")
            {
                TempData["Error"] =
                    "No se encontró un registro de personal activo asociado a su cuenta.";

                return RedirectToAction(nameof(Index));
            }

            await CargarListasAsync(personalActual.Id);

            return View();
        }

        // ==========================================
        // 3. REGISTRAR CONSULTA - POST
        // ==========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Veterinario")]
        public async Task<IActionResult> Create(Consulta consulta)
        {
            var personalActual = await ObtenerPersonalUsuarioActualAsync();

            if (personalActual == null ||
                personalActual.EstadoLaboral != "Activo")
            {
                return Forbid();
            }

            // El responsable se determina exclusivamente en el servidor.
            consulta.PersonalId = personalActual.Id;

            ModelState.Remove(nameof(Consulta.PersonalId));
            ModelState.Remove(nameof(Consulta.Mascota));
            ModelState.Remove(nameof(Consulta.Cita));
            ModelState.Remove(nameof(Consulta.Personal));

            if (consulta.FechaHora == DateTime.MinValue)
            {
                ModelState.AddModelError(
                    nameof(consulta.FechaHora),
                    "Debe ingresar una fecha y hora válidas.");
            }

            bool mascotaExiste = await _context.Mascotas
                .AnyAsync(m => m.Id == consulta.MascotaId);

            if (!mascotaExiste)
            {
                ModelState.AddModelError(
                    nameof(consulta.MascotaId),
                    "La mascota seleccionada no existe.");
            }

            Cita? citaSeleccionada = null;

            if (consulta.CitaId.HasValue)
            {
                citaSeleccionada = await _context.Citas
                    .FirstOrDefaultAsync(c => c.Id == consulta.CitaId.Value);

                if (citaSeleccionada == null)
                {
                    ModelState.AddModelError(
                        nameof(consulta.CitaId),
                        "La cita seleccionada no existe.");
                }
                else
                {
                    if (citaSeleccionada.MascotaId != consulta.MascotaId)
                    {
                        ModelState.AddModelError(
                            nameof(consulta.CitaId),
                            "La cita no pertenece a la mascota seleccionada.");
                    }

                    if (citaSeleccionada.PersonalId != personalActual.Id)
                    {
                        ModelState.AddModelError(
                            nameof(consulta.CitaId),
                            "Solo puede asociar citas asignadas a usted.");
                    }

                    if (citaSeleccionada.Estado != "Pendiente" &&
                        citaSeleccionada.Estado != "Confirmada")
                    {
                        ModelState.AddModelError(
                            nameof(consulta.CitaId),
                            "Solo se pueden asociar citas pendientes o confirmadas.");
                    }

                    bool citaYaUtilizada = await _context.Consultas
                        .AnyAsync(c => c.CitaId == consulta.CitaId);

                    if (citaYaUtilizada)
                    {
                        ModelState.AddModelError(
                            nameof(consulta.CitaId),
                            "Esta cita ya tiene una consulta registrada.");
                    }
                }
            }

            if (ModelState.IsValid)
            {
                _context.Consultas.Add(consulta);

                if (citaSeleccionada != null)
                {
                    citaSeleccionada.Estado = "Atendida";
                }

                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            await CargarListasAsync(
                personalActual.Id,
                consulta.MascotaId,
                consulta.CitaId);

            return View(consulta);
        }

        // ==========================================
        // 4. EDITAR CONSULTA - GET
        // ==========================================
        // El veterinario solo puede editar sus consultas.
        [Authorize(Roles = "Veterinario")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var personalActual = await ObtenerPersonalUsuarioActualAsync();

            if (personalActual == null ||
                personalActual.EstadoLaboral != "Activo")
            {
                return Forbid();
            }

            var consulta = await _context.Consultas
                .FirstOrDefaultAsync(c =>
                    c.Id == id &&
                    c.PersonalId == personalActual.Id);

            if (consulta == null)
                return NotFound();

            await CargarListasAsync(
                personalActual.Id,
                consulta.MascotaId,
                consulta.CitaId);

            return View(consulta);
        }

        // ==========================================
        // 5. EDITAR CONSULTA - POST
        // ==========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Veterinario")]
        public async Task<IActionResult> Edit(int id, Consulta consulta)
        {
            if (id != consulta.Id)
                return NotFound();

            var personalActual = await ObtenerPersonalUsuarioActualAsync();

            if (personalActual == null ||
                personalActual.EstadoLaboral != "Activo")
            {
                return Forbid();
            }

            // Buscar únicamente una consulta del veterinario actual.
            var consultaExistente = await _context.Consultas
                .FirstOrDefaultAsync(c =>
                    c.Id == id &&
                    c.PersonalId == personalActual.Id);

            if (consultaExistente == null)
                return NotFound();

            // No aceptar cambios de responsable desde el formulario.
            consulta.PersonalId = personalActual.Id;

            ModelState.Remove(nameof(Consulta.PersonalId));
            ModelState.Remove(nameof(Consulta.Mascota));
            ModelState.Remove(nameof(Consulta.Cita));
            ModelState.Remove(nameof(Consulta.Personal));

            if (consulta.FechaHora == DateTime.MinValue)
            {
                ModelState.AddModelError(
                    nameof(consulta.FechaHora),
                    "Debe ingresar una fecha y hora válidas.");
            }

            bool mascotaExiste = await _context.Mascotas
                .AnyAsync(m => m.Id == consulta.MascotaId);

            if (!mascotaExiste)
            {
                ModelState.AddModelError(
                    nameof(consulta.MascotaId),
                    "La mascota seleccionada no existe.");
            }

            Cita? citaSeleccionada = null;

            if (consulta.CitaId.HasValue)
            {
                citaSeleccionada = await _context.Citas
                    .FirstOrDefaultAsync(c => c.Id == consulta.CitaId.Value);

                if (citaSeleccionada == null)
                {
                    ModelState.AddModelError(
                        nameof(consulta.CitaId),
                        "La cita seleccionada no existe.");
                }
                else
                {
                    if (citaSeleccionada.MascotaId != consulta.MascotaId)
                    {
                        ModelState.AddModelError(
                            nameof(consulta.CitaId),
                            "La cita no pertenece a la mascota seleccionada.");
                    }

                    if (citaSeleccionada.PersonalId != personalActual.Id)
                    {
                        ModelState.AddModelError(
                            nameof(consulta.CitaId),
                            "Solo puede asociar citas asignadas a usted.");
                    }

                    bool esLaMismaCita =
                        consultaExistente.CitaId == citaSeleccionada.Id;

                    bool estadoElegible =
                        citaSeleccionada.Estado == "Pendiente" ||
                        citaSeleccionada.Estado == "Confirmada";

                    if (!esLaMismaCita && !estadoElegible)
                    {
                        ModelState.AddModelError(
                            nameof(consulta.CitaId),
                            "La nueva cita debe estar pendiente o confirmada.");
                    }

                    bool citaYaUtilizada = await _context.Consultas
                        .AnyAsync(c =>
                            c.CitaId == citaSeleccionada.Id &&
                            c.Id != consultaExistente.Id);

                    if (citaYaUtilizada)
                    {
                        ModelState.AddModelError(
                            nameof(consulta.CitaId),
                            "Esta cita ya está asociada a otra consulta.");
                    }
                }
            }

            if (ModelState.IsValid)
            {
                consultaExistente.MascotaId = consulta.MascotaId;
                consultaExistente.CitaId = consulta.CitaId;
                consultaExistente.PersonalId = personalActual.Id;
                consultaExistente.FechaHora = consulta.FechaHora;
                consultaExistente.Motivo = consulta.Motivo;
                consultaExistente.Sintomas = consulta.Sintomas;
                consultaExistente.Diagnostico = consulta.Diagnostico;
                consultaExistente.Tratamiento = consulta.Tratamiento;
                consultaExistente.Observaciones = consulta.Observaciones;

                // La nueva cita queda atendida.
                // La cita anterior conserva su estado histórico.
                if (citaSeleccionada != null)
                {
                    citaSeleccionada.Estado = "Atendida";
                }

                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            await CargarListasAsync(
                personalActual.Id,
                consulta.MascotaId,
                consulta.CitaId);

            return View(consulta);
        }

        // ==========================================
        // 6. DETALLES DE CONSULTA
        // ==========================================
        // Administrador y Veterinario pueden consultar
        // cualquier consulta médica.
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            if (User.IsInRole("Veterinario"))
            {
                var personalActual = await ObtenerPersonalUsuarioActualAsync();
                ViewBag.PersonalActualId = personalActual?.Id;
            }
            else
            {
                ViewBag.PersonalActualId = null;
            }

            var consulta = await _context.Consultas
                .Include(c => c.Mascota)
                    .ThenInclude(m => m!.Propietario)
                .Include(c => c.Cita)
                .Include(c => c.Personal)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (consulta == null)
                return NotFound();

            return View(consulta);
        }

        // ==========================================
        // 7. CONFIRMAR ELIMINACIÓN - GET
        // ==========================================
        [Authorize(Roles = "Veterinario")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var personalActual = await ObtenerPersonalUsuarioActualAsync();

            if (personalActual == null ||
                personalActual.EstadoLaboral != "Activo")
            {
                return Forbid();
            }

            var consulta = await _context.Consultas
                .Include(c => c.Mascota)
                    .ThenInclude(m => m!.Propietario)
                .Include(c => c.Cita)
                .FirstOrDefaultAsync(c =>
                    c.Id == id &&
                    c.PersonalId == personalActual.Id);

            if (consulta == null)
                return NotFound();

            return View(consulta);
        }

        // ==========================================
        // 8. ELIMINAR CONSULTA - POST
        // ==========================================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Veterinario")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var personalActual = await ObtenerPersonalUsuarioActualAsync();

            if (personalActual == null ||
                personalActual.EstadoLaboral != "Activo")
            {
                return Forbid();
            }

            var consulta = await _context.Consultas
                .FirstOrDefaultAsync(c =>
                    c.Id == id &&
                    c.PersonalId == personalActual.Id);

            if (consulta == null)
                return NotFound();

            // La cita asociada conserva el estado Atendida.
            _context.Consultas.Remove(consulta);

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // ==========================================
        // MÉTODOS PRIVADOS DE APOYO
        // ==========================================

        private async Task<Personal?> ObtenerPersonalUsuarioActualAsync()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return null;

            return await _context.Personal
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.IdentityUserId == user.Id);
        }

        private async Task CargarListasAsync(
            int personalId,
            int? mascotaSeleccionada = null,
            int? citaSeleccionada = null)
        {
            var mascotas = await _context.Mascotas
                .Include(m => m.Propietario)
                .OrderBy(m => m.Nombre)
                .ToListAsync();

            ViewBag.MascotaId = new SelectList(
                mascotas.Select(m => new
                {
                    m.Id,
                    NombreCompleto = m.Nombre + " - " +
                        (m.Propietario != null
                            ? m.Propietario.Nombres + " " +
                              m.Propietario.Apellidos
                            : "Sin propietario")
                }),
                "Id",
                "NombreCompleto",
                mascotaSeleccionada
            );

            // Solo se muestran citas del veterinario actual.
            // Se incluyen citas disponibles y la cita actual en edición.
            var citas = await _context.Citas
                .Include(c => c.Mascota)
                .Where(c =>
                    c.PersonalId == personalId &&
                    (
                        c.Estado == "Pendiente" ||
                        c.Estado == "Confirmada" ||
                        c.Id == citaSeleccionada
                    ) &&
                    (
                        !_context.Consultas.Any(x => x.CitaId == c.Id) ||
                        c.Id == citaSeleccionada
                    )
                )
                .OrderByDescending(c => c.FechaHora)
                .ToListAsync();

            ViewBag.CitaId = new SelectList(
                citas.Select(c => new
                {
                    c.Id,
                    Descripcion = "Cita #" + c.Id + " - " +
                        c.Mascota!.Nombre + " - " +
                        c.FechaHora.ToString("dd/MM/yyyy HH:mm") +
                        " (" + c.Estado + ")"
                }),
                "Id",
                "Descripcion",
                citaSeleccionada
            );
        }
    }
}