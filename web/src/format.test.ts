import { describe, expect, it } from 'vitest'
import { formatDate, formatDateTime, formatTime, todayIsoDate } from './format'

describe('format', () => {
  it('muestra una fecha sin hora tal cual, sin zonas horarias', () => {
    expect(formatDate('2026-11-26')).toBe('26/11/2026')
  })

  it('muestra fecha y hora con dos dígitos y 24 h', () => {
    expect(formatDateTime('2026-11-26T07:23:00')).toMatch(/^26\/11\/2026,? 07:23$/)
  })

  it('muestra solo la hora', () => {
    expect(formatTime('2026-11-26T19:05:00')).toBe('19:05')
  })

  it('hoy como fecha de la API, con la fecha local del puesto', () => {
    expect(todayIsoDate(new Date(2026, 0, 5, 23, 59))).toBe('2026-01-05')
  })

  it('sin dato, una raya', () => {
    expect(formatDateTime(null)).toBe('—')
    expect(formatTime(undefined)).toBe('—')
  })
})
