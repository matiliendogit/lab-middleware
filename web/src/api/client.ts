// Todas las llamadas HTTP pasan por acá (CLAUDE.md, front): ningún fetch fuera de src/api.

/** Un error de la API, con el ProblemDetails que manda el backend (doc 02 §6). */
export class ApiError extends Error {
  readonly status: number
  readonly title: string

  constructor(status: number, title: string, detail: string) {
    super(detail)
    this.status = status
    this.title = title
  }

  /** 409: otro puesto cambió lo mismo antes (escenario 11). Hay que volver a leer. */
  get isConflict(): boolean {
    return this.status === 409
  }
}

interface ProblemDetails {
  title?: string
  detail?: string
}

export async function request<T>(method: 'GET' | 'POST' | 'PUT', url: string, body?: unknown): Promise<T> {
  const response = await fetch(url, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })

  if (!response.ok) {
    throw await toApiError(response)
  }

  return (await response.json()) as T
}

async function toApiError(response: Response): Promise<ApiError> {
  let problem: ProblemDetails = {}
  try {
    problem = (await response.json()) as ProblemDetails
  } catch {
    // Sin ProblemDetails (por ejemplo, un 404 vacío): alcanza con el código.
  }

  const title = problem.title ?? `Error ${response.status}`
  return new ApiError(response.status, title, problem.detail ?? title)
}
