# Datos de prueba: mocks y datos locales

**Regla (decisión de MATI, 30/11/2026):** al repositorio, aunque sea privado, **no se suben datos de prueba reales ni capturados**. Solo van mocks sintéticos y esta guía.

| Dónde | Qué | ¿Va a git? |
|---|---|---|
| `tests/mocks/` | Mocks **sintéticos**, generados para las pruebas | Sí |
| `datos-locales/` | Mensajes reales anonimizados, capturas de ReceptorLis, PDF de ejemplo del laboratorio, capturas de pantalla del equipo | **No** (está en `.gitignore`) |

Las pruebas que usan `datos-locales/` se marcan con la categoría `DatosLocales` y **se saltean solas si la carpeta no existe**, para que el proyecto compile y pruebe en cualquier PC. En la PC de MATI corren siempre: así se cumple R38 (probar con bytes reales del equipo).

## Formato de los mensajes del BS-200E (`.bin`)

Cada archivo tiene uno o varios mensajes HL7 2.3.1, **byte a byte**, uno detrás de otro, sin separadores extra:

```
0x0B  MSH|...<0x0D>  PID|...<0x0D>  OBR|...<0x0D>  OBX|...<0x0D>  0x1C 0x0D
```

- Sin `0x0A`. Codificación ISO 8859-1.
- Separadores `|` por segmento en el equipo real: `MSH` 20, `PID` 31, `OBR` 48, `OBX` 18.
- Un `OBX` por mensaje (una prueba).
- Detalle de cada campo: `docs/base_recepcion_BS-200E.md` §6. Los mensajes reales de ejemplo (anexo A) no están en el repositorio: ver `datos-locales/base_anexoA_mensajes.md`.

## Mocks incluidos (`tests/mocks/bs200e/`)

Generados copiando la estructura exacta del mensaje real 1 del anexo A (mismos campos y misma cantidad de separadores; se verificó que con los valores originales reproduce el mensaje 1 byte a byte) y cambiando solo protocolo, muestra, prueba, valor y unidad. Coinciden con los protocolos de prueba 167541 y 167662.

| Archivo | `PID-5` | Muestra (`OBR-3`) | Pruebas | Resultado esperado del cruce |
|---|---|---|---|---|
| `01_167541_rutina.bin` | `167541 LEZANO` | 21 | 12: GLU 412, UREA 902, CREA 192, GOT 873, GPT 874, FAL 357, BT 1101, BD 1102, BI 1103, COL 174, TG 876, GGT 420 | Todo asignado al 167541 |
| `02_167662_rutina_urgente.bin` | `167662 GIMENEZ` | 22, urgente (`OBR-5` = Y) | GLU, UREA, CREA, LAC 592 | Asignado al 167662, urgente |
| `03_167541_dilucion.bin` | `167541 DIL 1/5` | 23 | UREA 0.246000 | Duplicado con la UREA de la muestra 21; factor ×5 propuesto; diluida preseleccionada |
| `04_167662_variante_wiener.bin` | `167662 GIMENEZ` | 22 | UREA WIENER 9021 | Duplicado con UREA 902 (R18); si Wiener está deshabilitada, "sin asignar" |
| `05_varios_protocolos.bin` | `167604/5 PEREZ` | 24 | GLU | Se expande a 167604 y 167605; sin PDF: "esperando protocolo" |
| `06_apellido_no_coincide.bin` | `167541 GOMEZ` | 25 | COL | "Sin asignar" con el 167541 propuesto |

**02/12:** se corrigieron horas imposibles en `MSH-7` de los mocks 01 y 02 (`…080063` y similares). El generador sumaba segundos al número `HHmmss` como si fuera un entero; ahora las horas son reales (08:00:07 a 08:01:52), con el mismo largo, así que no cambió ningún tamaño ni separador.

Valores tomados de informes ficticios. **Las unidades son ilustrativas**: solo GLU (g/L) y GOT/GPT (U/L) están confirmadas en mensajes reales.

La estructura de los mocks (marco, segmentos, separadores, cantidad de mensajes) y la de los archivos de `datos-locales/bs200e/` la verifican las pruebas de `tests/LabMiddleware.Instruments.Bs200e.Tests` (`MockMessageTests` y `LocalDataMessageTests`).

Los mocks también viajan con `Bs200eSim`: se copian a la carpeta `scenarios/` de la herramienta y se mandan con `Bs200eSim scenario <nombre>`, por ejemplo `scenario 01_167541_rutina`. Así sirven también en LABO-05 (H13), donde no está el repositorio.

## PDF de protocolo

No hay PDF en el repositorio. Las pruebas del lector **generan PDF mock** que imitan el formato real descrito en `docs/05-entrada-de-protocolos-pdf.md` §2 (rótulos, renglones, separadores de 49 guiones, `código- NOMBRE`, subítems del hepatograma), para los protocolos 167541 y 167662. Los PDF de ejemplo del laboratorio van a `datos-locales/pdf/` y se usan en pruebas `DatosLocales`.

## Qué poner en `datos-locales/`

```
datos-locales/
├─ base_anexoA_mensajes.md   anexo A de la base (texto), sacado del repositorio
├─ bs200e/        anexoA_mensaje1..4.bin, anexoA_sesion_completa.bin,
│                 anexoB_ack1..4.bin, control_20261105_reconstruido.bin
├─ pdf/           P 167541 LEZANO.pdf, P 167662 GIMENEZ.pdf, informes del LIS
├─ capturas/      crudo_AAAAMMDD_IP.bin de ReceptorLis (sin anonimizar)
└─ anonimizados/  salida de Bs200eSim anonymize
```

`capturas/` sale de la carpeta ReceptorLis de Drive (registros `crudo_*.bin` y `legible_*.txt`, más la base original con el anexo A); de ahí se arman los archivos de `bs200e/`. Los PDF de `pdf/` los copia MATI. Ver `docs/11` §1.2.
