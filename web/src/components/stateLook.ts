import type { DeterminationState, ProtocolStatus } from '../api/endpoints'
import { determinationStateLabels, protocolStatusLabels } from '../labels'

export type ChipColor = 'default' | 'success' | 'warning' | 'info' | 'error'
export type ChipIcon = 'received' | 'review' | 'waiting' | 'other' | 'unknown'

/** Cómo se muestra un estado: el color nunca va solo, siempre con texto e ícono (doc 07 §1.1). */
export interface ChipLook {
  label: string
  color: ChipColor
  icon: ChipIcon
}

export function determinationChip(state: DeterminationState): ChipLook {
  const label = determinationStateLabels[state]
  switch (state) {
    case 'Received':
      return { label, color: 'success', icon: 'received' }
    case 'InReview':
      return { label, color: 'warning', icon: 'review' }
    case 'Pending':
      return { label, color: 'info', icon: 'waiting' }
    case 'NotDoneByThisDevice':
      return { label, color: 'default', icon: 'other' }
    case 'UnknownPractice':
      return { label, color: 'error', icon: 'unknown' }
  }
}

export function protocolChip(status: ProtocolStatus): ChipLook {
  const label = protocolStatusLabels[status]
  switch (status) {
    case 'Complete':
      return { label, color: 'success', icon: 'received' }
    case 'InReview':
      return { label, color: 'warning', icon: 'review' }
    case 'Partial':
      return { label, color: 'info', icon: 'waiting' }
  }
}
