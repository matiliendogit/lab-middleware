import type { DeterminationState, ProtocolStatus, ReviewCaseType, Schemas } from './api/endpoints'

// Textos en español de lo que la API manda por nombre. Solo presentación: las reglas están en el backend.

export const determinationStateLabels: Record<DeterminationState, string> = {
  Pending: 'Pendiente',
  Received: 'Recibida',
  InReview: 'En revisión',
  NotDoneByThisDevice: 'Otro equipo',
  UnknownPractice: 'Práctica desconocida',
}

export const protocolStatusLabels: Record<ProtocolStatus, string> = {
  Partial: 'Parcial',
  InReview: 'Con revisión',
  Complete: 'Completo',
}

export const testKindLabels: Record<Schemas['TestKind'], string> = {
  Measured: 'Medida',
  CalculatedByDevice: 'Calculada por el equipo',
  TypedInDevice: 'Cargada en el equipo',
  Unknown: 'Desconocida',
}

export const caseTypeLabels: Record<ReviewCaseType, string> = {
  PdfRejected: 'PDF rechazado',
  ProtocolReprintedWithChanges: 'Reimpresión con cambios',
  UnknownPractice: 'Práctica desconocida',
  UninterpretableMessage: 'Mensaje no interpretable',
  IdentificationToReview: 'Identificación a revisar',
  InconsistentGroup: 'Grupo inconsistente',
  ResultWithParseIssues: 'Valor no numérico',
  RetransmissionProbable: 'Retransmisión probable',
  UnknownTestCode: 'Código sin mapeo',
  InactiveVariant: 'Variante desactivada',
  SeveralProtocols: 'Varios protocolos',
  ProtocolNotFound: 'Protocolo no encontrado',
  TestNotRequested: 'Prueba no pedida',
  SurnameMismatch: 'Apellido no coincide',
  Duplicate: 'Duplicado',
  DilutionToConfirm: 'Dilución a confirmar',
  LdlCriteriaNotMet: 'LDL: criterio no cumplido',
  CorrectedCalciumNotApplicable: 'Calcio corregido: no aplica',
  CalculatedCriteriaUnverifiable: 'Calculada sin verificar',
  OperandModified: 'Operando modificado',
  UnassignedByOperator: 'Desasignado',
}

/** Los avisos de las calculadas que el operador puede aceptar sin cambiar el valor (el backend lo valida igual). */
export const acceptableCaseTypes: ReviewCaseType[] = [
  'LdlCriteriaNotMet',
  'CorrectedCalciumNotApplicable',
  'CalculatedCriteriaUnverifiable',
  'OperandModified',
]
