import { useMutation, useQueryClient } from '@tanstack/react-query'

/** Lo que devuelven las acciones: los avisos del backend (por ejemplo, el de la dilución automática). */
interface ActionResult {
  warnings: string[]
}

/**
 * Corre una acción del operador. Termine bien o mal, vuelve a pedir todos los datos: si otro puesto cambió algo
 * (409), la pantalla muestra enseguida lo nuevo.
 */
export function useApiAction() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (call: () => Promise<ActionResult>) => call(),
    onSettled: () => queryClient.invalidateQueries(),
  })
}
