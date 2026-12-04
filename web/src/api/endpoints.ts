import { request } from './client'
import type { components } from './schema'

// Los tipos salen del contrato (api/openapi.json, K29): no se escriben a mano.
export type Schemas = components['schemas']
export type ActionResponse = Schemas['ActionResponse']
export type CaseDto = Schemas['CaseDto']
export type DeterminationDto = Schemas['DeterminationDto']
export type DeterminationState = Schemas['DeterminationState']
export type ProtocolDetailDto = Schemas['ProtocolDetailDto']
export type ProtocolFilter = Schemas['ProtocolFilter']
export type ProtocolStatus = Schemas['ProtocolStatus']
export type ProtocolSummaryDto = Schemas['ProtocolSummaryDto']
export type ResultDto = Schemas['ResultDto']
export type ReviewCaseType = Schemas['ReviewCaseType']
export type ReviewTab = Schemas['ReviewTab']
export type StatusDto = Schemas['StatusDto']
export type MappingDto = Schemas['MappingDto']
export type OrderPatient = Schemas['OrderPatient']
export type PracticeDto = Schemas['PracticeDto']
export type SheetDto = Schemas['SheetDto']

export const api = {
  status: () => request<StatusDto>('GET', '/api/status'),

  protocols: (filter: ProtocolFilter, search: string) =>
    request<ProtocolSummaryDto[]>('GET', `/api/protocols?filter=${filter}&search=${encodeURIComponent(search)}`),

  protocol: (number: string) => request<ProtocolDetailDto>('GET', `/api/protocols/${encodeURIComponent(number)}`),

  history: (resultId: number) => request<Schemas['HistoryEntryDto'][]>('GET', `/api/results/${resultId}/history`),

  applyFactor: (body: Schemas['FactorRequest']) => request<ActionResponse>('POST', '/api/results/factor', body),

  correct: (resultId: number, body: Schemas['CorrectionRequest']) =>
    request<ActionResponse>('POST', `/api/results/${resultId}/correction`, body),

  setDoubtful: (resultId: number, body: Schemas['DoubtfulRequest']) =>
    request<ActionResponse>('POST', `/api/results/${resultId}/doubtful`, body),

  restore: (resultId: number, body: Schemas['RestoreRequest']) =>
    request<ActionResponse>('POST', `/api/results/${resultId}/restore`, body),

  assign: (resultId: number, body: Schemas['AssignRequest']) =>
    request<ActionResponse>('POST', `/api/results/${resultId}/assign`, body),

  unassign: (resultId: number, body: Schemas['UnassignRequest']) =>
    request<ActionResponse>('POST', `/api/results/${resultId}/unassign`, body),

  choose: (determinationId: number, body: Schemas['ChooseRequest']) =>
    request<ActionResponse>('POST', `/api/determinations/${determinationId}/choose`, body),

  cases: (tab: ReviewTab) => request<CaseDto[]>('GET', `/api/cases?tab=${tab}`),

  waitingResults: () => request<ResultDto[]>('GET', '/api/waiting-results'),

  confirmDilution: (caseId: number, body: Schemas['ConfirmDilutionRequest']) =>
    request<ActionResponse>('POST', `/api/cases/${caseId}/confirm-dilution`, body),

  accept: (caseId: number, body: Schemas['AcceptRequest']) =>
    request<ActionResponse>('POST', `/api/cases/${caseId}/accept`, body),

  discard: (caseId: number, body: Schemas['DiscardRequest']) =>
    request<ActionResponse>('POST', `/api/cases/${caseId}/discard`, body),

  assignSample: (sampleId: number, body: Schemas['AssignSampleRequest']) =>
    request<Schemas['AssignSampleResponse']>('POST', `/api/samples/${sampleId}/assign`, body),

  samples: () => request<Schemas['SampleDto'][]>('GET', '/api/samples'),

  controls: () => request<Schemas['ControlDto'][]>('GET', '/api/controls'),

  config: () => request<Schemas['ConfigDto']>('GET', '/api/config'),

  updateMapping: (testCode: string, body: Schemas['MappingUpdateRequest']) =>
    request<ActionResponse>('PUT', `/api/config/mapping/${encodeURIComponent(testCode)}`, body),

  createProtocol: (body: Schemas['CreateProtocolRequest']) => request<ActionResponse>('POST', '/api/protocols', body),

  editProtocol: (protocolId: number, body: Schemas['EditProtocolRequest']) =>
    request<ActionResponse>('PUT', `/api/protocols/${protocolId}`, body),

  sheet: (number: string) => request<SheetDto>('GET', `/api/protocols/${encodeURIComponent(number)}/sheet`),

  print: (number: string) => request<SheetDto>('POST', `/api/protocols/${encodeURIComponent(number)}/prints`),
}
