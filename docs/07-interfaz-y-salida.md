# 07. Interfaz y salida

Pantallas conceptuales: qué muestra cada una y qué acciones permite. No es un diseño visual.

## 1. Criterios

- **Menos pasos** (D12): sin inicio de sesión; las acciones frecuentes (asignar, aplicar factor, imprimir) a uno o dos clics.
- **Actualización en vivo** en los 4 puestos: si un puesto asigna un resultado, los otros lo ven sin recargar. **[Decisión] MATI (03/12):** sin SignalR. El front vuelve a pedir los datos a la API cada 5 s con TanStack Query, y enseguida después de cada acción propia. Lo de otro puesto aparece en 5 s como mucho.
- **Acceso [Decisión] MATI (03/12):** cualquier PC de la LAN, sin usuarios (D12). Cada acción guarda la IP del puesto en la auditoría (doc 03 §5).
- **Valores (H10a):** la API los manda como texto ya formateado, con coma, sin separador de miles y con los decimales del mapeo (`ValueFormatter`).
  - **[Decisión] MATI (03/12):** sin decimales cargados, van como los manda el equipo, sin ceros de más (0.900000 → 0,9).
  - El redondeo es medio hacia arriba y queda provisorio hasta confirmar el del LIS (P10).
- **Bandeja (H10a):** qué pestaña lleva cada caso lo decide el backend (`ReviewTabs`).
  - **Sin asignar:** protocolo no encontrado, prueba no pedida, código sin mapeo, variante inactiva y desasignado por el operador.
  - **Revisión:** el resto.
  - **Esperando protocolo:** los resultados pendientes sin caso.
- **Tecnología:** front React + TypeScript que consume la API REST (D31). Las pantallas solo muestran y mandan acciones; las reglas (cruce, factor, redondeo, coma decimal) las aplica el backend.
- **Conflictos entre puestos:** si dos operadores editan lo mismo a la vez, gana el primero y el segundo recibe un aviso con el valor nuevo; nunca se pisa en silencio. [Propuesta]
- **Lo original siempre a un clic** (R33, R37).

### 1.1 Tema visual (D32)

Componentes con **Material UI (MUI)**. Paleta apta para salud: fondo blanco y gris claro, texto gris oscuro, azul como color de acción. Todos los pares de texto y fondo de esta tabla cumplen **WCAG AA** (contraste de 4,5:1 o más, calculado). [Decisión] los colores base; [Propuesta] los valores exactos.

| Rol | Color | Uso | Contraste |
|---|---|---|---|
| `primary` | `#1565C0` (oscuro `#0D47A1`, claro `#E3F2FD`) | Botones principales, enlaces, fila seleccionada (fondo claro con texto oscuro) | 5,75 sobre blanco; 7,56 oscuro sobre claro |
| `secondary` | `#546E7A` (gris azulado) | Acciones secundarias, filtros | 5,40 sobre blanco |
| `background` | `default` `#F5F7FA`, `paper` `#FFFFFF` | Fondo de página y de tablas o tarjetas | — |
| `text` | `primary` `#1F2933`, `secondary` `#52606D` | Texto principal y auxiliar | 13,75 y 6,02 sobre `#F5F7FA` |
| `divider` | `#D9E2EC` | Bordes de tabla | Decorativo |
| `error` | `#B71C1C` sobre `#FDECEA` | PDF rechazado, equipo desconectado, mensaje no interpretable. A futuro, valor fuera de rango (P-D9) | 5,74 |
| `warning` | `#8A4B00` sobre `#FFF4E5` | En revisión, dudoso, dilución a confirmar, **dilución automática del equipo** (D33), editado después de imprimir | 6,26 |
| `success` | `#1B5E20` sobre `#EDF7ED` | Completo, asignado, conectado | 7,17 |
| `info` | `#01579B` sobre `#E5F4FD` | Esperando protocolo, avisos neutros | 6,59 |

Reglas:
- **El color nunca va solo:** cada estado lleva texto o ícono (por ejemplo, "↑ Alto" o un chip "Revisión"). Sirve para daltonismo y para pantallas mal calibradas.
- **Fuera de rango: no se marca en la versión 1.** Los rangos no están definidos y el equipo tampoco los tiene configurados (P-D9). El color `error` queda reservado para cuando se definan.
- **Dilución automática del equipo** (D33): chip "Dil. auto" en el detalle y en la bandeja de revisión; en la hoja, pendiente hasta que el operador lo acepte.
- Sin modo oscuro en la versión 1. Tipografía de MUI (Roboto) a tamaño base 14 px; tablas en modo `small` para ver más filas.
- La hoja impresa (§3) no usa colores: sale en blanco y negro.

Tema para `web/src/theme.ts`:

```ts
import { createTheme } from '@mui/material/styles';

// D32: paleta apta para salud (blanco, gris, azul). Contrastes en docs/07 §1.1.
export const theme = createTheme({
  palette: {
    mode: 'light',
    primary: { main: '#1565C0', dark: '#0D47A1', light: '#E3F2FD', contrastText: '#FFFFFF' },
    secondary: { main: '#546E7A', contrastText: '#FFFFFF' },
    background: { default: '#F5F7FA', paper: '#FFFFFF' },
    text: { primary: '#1F2933', secondary: '#52606D' },
    divider: '#D9E2EC',
    error: { main: '#B71C1C', light: '#FDECEA', contrastText: '#FFFFFF' },
    warning: { main: '#8A4B00', light: '#FFF4E5', contrastText: '#FFFFFF' },
    success: { main: '#1B5E20', light: '#EDF7ED', contrastText: '#FFFFFF' },
    info: { main: '#01579B', light: '#E5F4FD', contrastText: '#FFFFFF' },
  },
  typography: { fontSize: 14 },
});
```

## 2. Pantallas

### 2.1 Estado (barra fija en todas las pantallas)

| Muestra | Origen |
|---|---|
| Conexión con el BS-200E: conectado desde hh:mm / desconectado desde hh:mm | R4, R36 |
| Último mensaje recibido: hh:mm | R4 |
| Carpeta de PDF: disponible / no disponible, último sondeo | [Propuesta] |
| Contadores: sin asignar, en revisión, esperando protocolo | R34 |

"Sin mensajes" se muestra como dato, no como alarma (R4).

### 2.2 Protocolos (pantalla principal)

Lista de protocolos del período de retención, con filtros (pendientes, completos, urgentes, impresos).

| Columna | Nota |
|---|---|
| Número de protocolo | Vigente; si se editó, marca y original al pasar el cursor |
| Paciente | Según Q7 |
| Urgente | Si alguna muestra asignada vino con `OBR-5` = Y (R31) |
| Avance | Recibidas / pedidas (por ejemplo, 3/5) |
| Estado | Completo, parcial, con revisión pendiente |
| Impreso | Cuándo, y si cambió algo después de imprimir |

**Detalle de protocolo:** una fila por determinación pedida (R30).

| Columna | Nota |
|---|---|
| Determinación | Nombre LIS |
| Valor | Redondeado según mapeo (R25, R33); con marca si fue editado |
| Unidad | Del mapeo |
| Estado | Recibida, pendiente, no la hace este equipo, sin código, en revisión (R30) |
| Detalle (desplegable) | Valor transmitido completo, `OBX-8`, `PID-5` completo, muestra del equipo, horas con su reloj, factor, motivo, historial (R28, R32, R33) |

Acciones: aplicar factor de dilución (a una o varias), corregir, marcar dudoso, elegir repetición, desasignar, editar datos del protocolo, imprimir o generar PDF.

### 2.3 Sin asignar y revisión

Una sola bandeja con dos pestañas, para que nada quede escondido (R34):

- **Sin asignar:** resultados o muestras sin protocolo claro. Cada uno muestra `PID-5` completo, protocolo extraído, pruebas y valores, y los **candidatos sugeridos con el motivo** ([06](06-cruce-y-asignacion.md) §4).
- **Revisión:** sin protocolo (R20), grupo inconsistente (R21), apellido que no coincide (D24), varios protocolos (D26), dilución a confirmar (D25), duplicado (R18), retransmisión probable, PDF rechazado, mensaje no interpretable.

Acciones: asignar, unir muestras ("es la misma muestra diluida"), elegir resultado, crear protocolo a mano, descartar con motivo.

**Esperando protocolo** se muestra aparte, con menos peso visual: no es un problema todavía.

### 2.4 Muestras del equipo

Vista tal como lo ve el equipo: por `OBR-3`, con `PID-5` completo (R32), urgente (R31), tipo de muestra y cada resultado. Sirve para comparar con la pantalla del BS-200E. Ordenada por hora de llegada (reloj host, R29).

### 2.5 Controles de calidad

Lista separada de los `MSH-16` = 2 (R15, R35): prueba, control, lote, nivel, media, DE, resultado, unidad. Solo lectura. Nunca se asignan a un protocolo. El seguimiento de controles internos es una fase futura (Q5 respondida).

### 2.6 Configuración

- **Mapeo de pruebas** (R27): código del equipo, nombre del equipo, código y nombre LIS, unidad, decimales, redondeo, si se transmite, orden en hoja.
- **Equipo:** puerto, IP autorizadas.
- **Carpeta de PDF:** ruta, intervalo de sondeo, plantilla de extracción.
- **Motivos de edición:** lista extensible (D7).
- **Retención** (D20) y tiempo de "esperando protocolo" a "sin asignar".

Todo cambio de configuración queda en auditoría. Como todos pueden editar (D10), un cambio en el mapeo afecta todas las hojas: se propone pedir confirmación explícita en esa pantalla. [Propuesta]

## 3. Hoja por protocolo

Una hoja por protocolo (D13); se imprime desde el navegador del puesto. La impresora se define más adelante (Q10).

**Decisiones de MATI (03/12, H11):**
- **Vista imprimible, sin biblioteca de PDF:** el backend arma cada renglón (`ProtocolSheetBuilder`) y el front lo muestra en `/protocolos/{número}/hoja`; para tener un PDF se elige "Guardar como PDF" en el diálogo del navegador. Cierra K13.
- **Encabezado (Q7):** número, fecha, paciente, edad, médico, obra social y renglón libre.
- **Prácticas de otros equipos:** en su lugar, en el orden del PDF, con "· otro equipo" (como el ejemplo de abajo).
- **"Imprimir" registra la impresión** (`protocol_print`: versión, hora, puesto y un resumen del contenido). Si el contenido cambia después, la lista y el detalle avisan "cambió desde la impresión".

### 3.1 Contenido

```
┌──────────────────────────────────────────────────────────┐
│ Protocolo 167541                     Fecha: 26/11/2026   │
│ Paciente: LEZANO ARTURO OSCAR   Edad: 75                 │
│ Obs.: MARTES/ TOMA SERVAL, COLESTEROL Y PROSTATA         │
├──────────────────────────────────────────────────────────┤
│ Determinación            Resultado     Unidad            │
│ Hemograma                · otro equipo                   │
│ Glucosa                  0,90          g/l               │
│ Urea                     · pend.                         │
│ Creatinina              *2,70          mg/dl             │
│ Hepatograma                                              │
│   GOT                    37            UI/l              │
│   GPT                    28            UI/l              │
│   FAL                    112           UI/l              │
│   Bilirrubina total      · pend.                         │
│   Bilirrubina directa    0,17          mgr%              │
│   Bilirrubina indirecta  · pend.                         │
│ Colesterol               143           mg/dl             │
│ Triglicéridos            165           mg/dl             │
│ GGT                      17            U/l               │
│ HbA1c                    · otro equipo                   │
│ Orina completa           · otro equipo                   │
├──────────────────────────────────────────────────────────┤
│ PARCIAL: 3 determinaciones del BS-200E pendientes        │
│ * valor modificado respecto del equipo (ver sistema)     │
│ Documento de trabajo. No es un informe validado.         │
│ Generado 30/11/2026 09:05 · versión 2                    │
└──────────────────────────────────────────────────────────┘
```

Ejemplo armado con el protocolo ficticio 167541 del 30/11: orden, nombres y unidades salen del protocolo y del informe final del LIS **[Hecho]**. Los valores son los del informe final ficticio. Qué determinaciones figuran como pendientes, la marca en creatinina y la línea "otro equipo" son ilustrativas. El acto bioquímico (001) no se imprime.

### 3.2 Reglas

| Regla | Origen |
|---|---|
| Decimales y unidad según el mapeo de cada prueba. | R25, R27 |
| Coma decimal siempre, sin separador de miles. | D21 |
| Los valores calculados por el equipo **no** llevan la marca de edición (no fueron modificados); se rotulan por nombre cuando hay ambigüedad: "LDL (calculada)" o "LDL (directa)" **en pantalla**; en la hoja figura solo "LDL", que es como la informa el LIS (Q18). Los cargados a mano en el middleware sí llevan la marca. | D9, D23 |
| Una calculada en revisión (criterio no cumplido, operando editado, LDL doble) se imprime como pendiente, no con su valor. | 06 §6bis |
| **Una sola marca** (por ejemplo `*`) para cualquier valor editado. Leyenda al pie. | D9 |
| Determinaciones no recibidas, sin código, no realizadas o en revisión: marca mínima de pendiente (por ejemplo `pend.`). | D15 |
| Si falta algo, encabezado o pie visible **"PARCIAL"** con la cuenta. El operador decide imprimir igual. | D14 |
| Pie: "Documento de trabajo. No es un informe validado." | [Propuesta] Reduce el riesgo de que la hoja circule como informe (el middleware no es fuente de verdad, [01](01-vision-alcance-decisiones.md) §1). |
| Número de versión y hora de generación. Si cambia algo después de imprimir, el protocolo lo muestra ("cambió desde la impresión"). | [Propuesta] Evita que el bioquímico trabaje con una hoja vieja. |
| El PDF generado no se guarda como dato; se puede regenerar. Se registra cuándo y qué versión se imprimió. | [Propuesta] |

**Observación crítica sobre la marca única.** Con una sola marca, quien lee la hoja impresa no distingue una dilución de una corrección o de un valor dudoso. Se respeta D9; si en la práctica genera consultas frecuentes, la alternativa de bajo costo es una letra por motivo (D, C, ?) en lugar del asterisco.

### 3.3 Orden

**Actualizado el 30/11:** las determinaciones se imprimen en el **orden del PDF del protocolo**, que es el mismo orden del informe final del LIS en los dos ejemplos **[Hecho]**. Así la hoja sigue el orden en que el bioquímico carga en el LIS. Dentro de un panel (hepatograma), el orden del catálogo. Se reemplaza la propuesta anterior (orden del mapeo).

Las prácticas administrativas (`001- ACTO BIOQUIMICO`) no se imprimen. Las que el BS-200E no hace (hemograma, orina, ionograma) aparecen con la marca mínima de pendiente (D15) o se agrupan al final como "otros equipos": a decidir con el laboratorio. [Propuesta]

**Unidades y decimales.** El informe final del LIS da la primera referencia real ([05](05-entrada-de-protocolos-pdf.md) §8): glucemia g/l con 2 decimales, GOT/GPT UI/l sin decimales, etc. **Separador decimal: coma, uniforme en toda la hoja y la web (D21).** Sin separador de miles. El valor transmitido completo (con punto, como llega del equipo) solo se ve en el detalle técnico de la pantalla, rotulado como "valor transmitido".
