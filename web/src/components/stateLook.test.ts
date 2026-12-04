import { describe, expect, it } from 'vitest'
import type { DeterminationState, ProtocolStatus } from '../api/endpoints'
import { determinationChip, protocolChip } from './stateLook'

const states: DeterminationState[] = ['Pending', 'Received', 'InReview', 'NotDoneByThisDevice', 'UnknownPractice']
const statuses: ProtocolStatus[] = ['Partial', 'InReview', 'Complete']

describe('stateChip', () => {
  it('cada estado de determinación tiene texto e ícono, no solo color', () => {
    for (const state of states) {
      const look = determinationChip(state)
      expect(look.label.length).toBeGreaterThan(0)
      expect(look.icon).toBeTruthy()
    }
  })

  it('los estados distintos se distinguen también por el ícono', () => {
    const icons = new Set(states.map((state) => determinationChip(state).icon))
    expect(icons.size).toBe(states.length)
  })

  it('en revisión es una advertencia y recibida es correcta (doc 07 §1.1)', () => {
    expect(determinationChip('InReview')).toEqual({ label: 'En revisión', color: 'warning', icon: 'review' })
    expect(determinationChip('Received').color).toBe('success')
  })

  it('cada estado de protocolo tiene texto e ícono', () => {
    for (const status of statuses) {
      expect(protocolChip(status).label.length).toBeGreaterThan(0)
      expect(protocolChip(status).icon).toBeTruthy()
    }
  })
})
