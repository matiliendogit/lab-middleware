// La única forma de mostrar fechas y horas (CLAUDE.md, front). Hora local del puesto, que es la del laboratorio.
const dateTimeFormat = new Intl.DateTimeFormat('es-AR', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  hour12: false,
})

const timeFormat = new Intl.DateTimeFormat('es-AR', { hour: '2-digit', minute: '2-digit', hour12: false })

/** Una fecha y hora de la API (ISO 8601): "26/11/2026, 07:23". Sin dato, una raya. */
export function formatDateTime(iso: string | null | undefined): string {
  if (!iso) {
    return '—'
  }

  return dateTimeFormat.format(new Date(iso))
}

/** Solo la hora: "07:23". Sin dato, una raya. */
export function formatTime(iso: string | null | undefined): string {
  if (!iso) {
    return '—'
  }

  return timeFormat.format(new Date(iso))
}

/** Hoy en el puesto, como fecha sin hora de la API ("2026-11-26"). */
export function todayIsoDate(now: Date = new Date()): string {
  const month = String(now.getMonth() + 1).padStart(2, '0')
  const day = String(now.getDate()).padStart(2, '0')
  return `${now.getFullYear()}-${month}-${day}`
}

/** Una fecha sin hora de la API ("2026-11-26"), sin pasar por zonas horarias: "26/11/2026". */
export function formatDate(isoDate: string): string {
  const [year, month, day] = isoDate.split('-')
  return `${day}/${month}/${year}`
}
