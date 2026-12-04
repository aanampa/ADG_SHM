# Especificación de integración: API de pagos y descuentos

**Sistema:** SHM – Sistema de Honorarios Médicos, Grupo San Pablo  
**Dirigido a:** equipo de HHMM  
**Versión:** 1.0 · **Fecha:** 03/12/2026 · **Elaborado por:** ADG Systems

## 1. Objetivo

HHMM informa a SHM los pagos realizados a las compañías médicas y médicos, con el detalle de sus descuentos. Por cada comprobante informado, SHM:

- guarda los datos del pago y los descuentos;
- marca la factura o recibo como **pagado**;
- marca la orden de pago como pagada cuando todos sus comprobantes lo están;
- muestra el pago y los descuentos en sus portales y notifica por correo a la compañía.

HHMM no necesita hacer ninguna llamada adicional para estas acciones. Los textos enviados (banco, cuenta, descripciones y documentos de los descuentos) **son visibles para la compañía médica**.

## 2. Datos de conexión

| Atributo | Valor |
|---|---|
| URL base – pruebas | Por confirmar |
| URL base – producción | Por confirmar |
| Protocolo | HTTP, JSON en UTF-8 |
| Autenticación | Esta versión no requiere autenticación |
| Registros por llamada | Máximo 1000 |

| Método | Ruta | Uso |
|---|---|---|
| `GET` | `/api/ProduccionInterface/test` | Verificar que el API responde |
| `POST` | `/api/ProduccionInterface/pagos` | Registrar pagos |

### 2.1 Verificación de conexión

`GET {urlBase}/api/ProduccionInterface/test` responde HTTP 200:

```json
{
  "status": "OK",
  "message": "API activa",
  "serverDateTime": "2026-12-03T10:30:00",
  "serverDateTimeUtc": "2026-12-03T15:30:00Z"
}
```

## 3. Condiciones para registrar un pago

1. El comprobante ya existe en SHM, dentro de la liquidación, sede y entidad médica que se indican.
2. El comprobante está incluido en una **orden de pago aprobada**, o ya figura como pagado (en ese caso se actualizan sus datos).
3. Se informa el **pago total** del comprobante. No se admiten pagos parciales.
4. El API **no anula pagos**.

## 4. Solicitud

`POST {urlBase}/api/ProduccionInterface/pagos` con `Content-Type: application/json`.

El cuerpo es un **arreglo**. Cada elemento informa el pago de **un comprobante** y tiene dos partes: `liquidacion` (datos del pago) y `descuentos` (detalle).

### 4.1 Ejemplo: factura

```json
[
  {
    "liquidacion": {
      "codigoSede": "14",
      "codigoLiquidacion": "483331",
      "numeroLiquidacion": "2026110005",
      "tipoEntidadMedica": "1",
      "codigoEntidad": "1158",
      "numeroComprobante": "FA-E001-0007006",
      "flgEstado": 6,
      "numeroOperacion": "0000001",
      "fechaOperacion": "30/11/2026",
      "descripcionBanco": "BANCO DE CREDITO DEL PERU",
      "numeroDeposito": "19100000000000",
      "mtoPago": 962.33,
      "numeroRetencion": null,
      "mtoRetencion": 0,
      "mtoDescuento": 1472.00
    },
    "descuentos": [
      {
        "tipoDescuento": "Dscto",
        "descripcionDescuento": "Descuentos de HHMM - Detracción Deudor",
        "mtoItem": 118.00,
        "numeroDocumento": "Dscto-650-0008799"
      },
      {
        "tipoDescuento": "Dscto",
        "descripcionDescuento": "Descuentos de HHMM - Factura de Venta",
        "mtoItem": 1062.00,
        "numeroDocumento": "Dscto-650-0008799"
      },
      {
        "tipoDescuento": "DT",
        "descripcionDescuento": "DETRACCION BANCARIA",
        "mtoItem": 292.00,
        "numeroDocumento": "DT--"
      }
    ]
  }
]
```

### 4.2 Ejemplo: recibo por honorarios

Datos ilustrativos: recibo de 1000.00, impuesto a la renta 80.00, un descuento de 50.00 y pago de 870.00.

```json
[
  {
    "liquidacion": {
      "codigoSede": "14",
      "codigoLiquidacion": "483331",
      "numeroLiquidacion": "2026110005",
      "tipoEntidadMedica": "0",
      "codigoEntidad": "2045",
      "numeroComprobante": "RH-E001-0000125",
      "flgEstado": 6,
      "numeroOperacion": "0000002",
      "fechaOperacion": "30/11/2026",
      "descripcionBanco": "BANCO DE CREDITO DEL PERU",
      "numeroDeposito": "19100000000001",
      "mtoPago": 870.00,
      "mtoDescuento": 50.00
    },
    "descuentos": [
      {
        "tipoDescuento": "Dscto",
        "descripcionDescuento": "Descuentos de HHMM - Factura de Venta",
        "mtoItem": 50.00,
        "numeroDocumento": "Dscto-650-0008800"
      }
    ]
  }
]
```

### 4.3 Objeto `liquidacion`

| Campo | Tipo | Oblig. | Máx. | Descripción |
|---|---|---|---|---|
| `codigoSede` | texto | Sí | 100 | Código de la sede |
| `codigoLiquidacion` | texto | Sí | 20 | Código de liquidación |
| `numeroLiquidacion` | texto | Sí | 10 | Número de liquidación |
| `tipoEntidadMedica` | texto | Sí | 1 | `"1"` = compañía médica, `"0"` = médico |
| `codigoEntidad` | texto | Sí | 100 | Código de la entidad médica |
| `numeroComprobante` | texto | Sí | 30 | Comprobante pagado, formato `TIPO-SERIE-NUMERO` |
| `flgEstado` | número | Sí | | Estado del pago. `6` = pagado; es el único valor aceptado |
| `numeroOperacion` | texto | Sí | 50 | Número de la operación de pago |
| `fechaOperacion` | texto | Sí | 10 | Fecha de pago, formato `dd/MM/yyyy`. No puede ser futura |
| `descripcionBanco` | texto | No | 120 | Nombre del banco de la cuenta de la compañía médica |
| `numeroDeposito` | texto | No | 120 | Número de la cuenta bancaria de la compañía médica en la que se realizó el pago |
| `mtoPago` | número | Sí | | Monto pagado |
| `numeroRetencion` | texto | No | 50 | Número del comprobante de retención |
| `mtoRetencion` | número | No | | Monto de retención. Si no se envía, es 0 |
| `mtoDescuento` | número | No | | Total de descuentos. Si no se envía, es 0 |

### 4.4 Arreglo `descuentos`

Puede ir vacío (`[]`) cuando `mtoDescuento` es 0.

| Campo | Tipo | Oblig. | Máx. | Descripción |
|---|---|---|---|---|
| `tipoDescuento` | texto | Sí | 20 | Tipo de descuento, por ejemplo `Dscto`. La detracción se identifica con `DT` |
| `descripcionDescuento` | texto | Sí | 300 | Descripción |
| `mtoItem` | número | Sí | | Monto del descuento |
| `numeroDocumento` | texto | No | 50 | Documento de referencia. Puede repetirse entre líneas. Para la detracción sin documento se admite `DT--` |

### 4.5 Formato de los datos

- Los campos de tipo **texto** van entre comillas, aunque contengan solo dígitos (`"codigoSede": "14"`). Un tipo de dato incorrecto provoca el rechazo de **toda la llamada** (HTTP 400).
- Los montos se envían como número JSON, con punto decimal, sin separador de miles, no negativos y con hasta 2 decimales.
- En `numeroComprobante`, la serie y el número deben corresponder al comprobante registrado en SHM. Los ceros a la izquierda del número no afectan la búsqueda.

## 5. Montos

| Comprobante | Cálculo esperado de `mtoPago` |
|---|---|
| Factura | total (subtotal + IGV) − `mtoDescuento` − `mtoRetencion` |
| Recibo por honorarios | monto del recibo − impuesto a la renta − `mtoDescuento` |

- `mtoDescuento` debe ser **exactamente igual a la suma de los `mtoItem`**. Si no lo es, el registro se rechaza.
- **Factura:** la detracción, cuando corresponde, se envía como una línea de `descuentos` con tipo `DT` y está incluida en `mtoDescuento`. No se resta por separado.
- **Recibo por honorarios:** el impuesto a la renta ya está registrado en SHM y **no debe enviarse como descuento**. `mtoRetencion` es solo informativo.
- Si `mtoPago` no coincide con el cálculo esperado, el pago **se registra igual** y la diferencia queda anotada en SHM para su revisión.

En el ejemplo 4.1, para una factura con total 2434.33: 2434.33 − 1472.00 = 962.33.

## 6. Reenvíos y correcciones

| Situación | Resultado |
|---|---|
| Primer envío de un comprobante | Pago registrado |
| Reenvío con datos idénticos | Se obvia; no se modifica nada |
| Reenvío con algún dato distinto | Los datos nuevos **reemplazan** a los anteriores |

- Para corregir un pago, envíe el registro **completo**, con **todos** sus descuentos.
- Ante una falla de comunicación o un error HTTP 500, se puede reenviar la misma solicitud sin riesgo de duplicar pagos.
- Una corrección **no** vuelve a enviar el correo a la compañía médica.
- Un mismo comprobante no debe repetirse dentro de una llamada.

## 7. Respuesta

### 7.1 Solicitud procesada (HTTP 200)

Se responde HTTP 200 **aunque algunos o todos los registros tengan error**. Se debe revisar el campo `estado` de cada elemento de `detalle`, que mantiene el orden del envío. Un registro con error no impide procesar los demás.

```json
{
  "isSuccess": true,
  "message": "Correcto.",
  "data": {
    "cantidadCreados": 1,
    "cantidadActualizados": 0,
    "cantidadObviados": 0,
    "cantidadErrores": 1,
    "totalProcesados": 2,
    "detalle": [
      {
        "codigoSede": "14",
        "codigoEntidad": "1158",
        "codigoLiquidacion": "483331",
        "numeroLiquidacion": "2026110005",
        "numeroComprobante": "FA-E001-0007006",
        "estado": "OK",
        "mensaje": "Pago registrado con 3 descuento(s)"
      },
      {
        "codigoSede": "14",
        "codigoEntidad": "1303",
        "codigoLiquidacion": "483331",
        "numeroLiquidacion": "2026110005",
        "numeroComprobante": "FA-F001-0000088",
        "estado": "ER",
        "mensaje": "No se encontro la factura en la liquidacion indicada"
      }
    ]
  },
  "errors": []
}
```

| Campo | Tipo | Descripción |
|---|---|---|
| `isSuccess` | booleano | `true` si la llamada fue procesada |
| `message` | texto | Mensaje general |
| `data` | objeto | Resultado. Es `null` cuando se rechaza toda la llamada |
| `errors` | arreglo de texto | Errores de toda la llamada |
| `data.cantidadCreados` | número | Pagos registrados por primera vez |
| `data.cantidadActualizados` | número | Pagos que reemplazaron datos anteriores |
| `data.cantidadObviados` | número | Pagos recibidos sin cambios |
| `data.cantidadErrores` | número | Registros con error |
| `data.totalProcesados` | número | Suma de las cuatro cantidades |
| `data.detalle[]` | arreglo | Un elemento por registro recibido, con los códigos y el comprobante enviados |
| `data.detalle[].estado` | texto | `OK` = procesado; `ER` = error, no se guardó |
| `data.detalle[].mensaje` | texto | Resultado o motivo del error |

### 7.2 Mensajes por registro

Con `estado` = `OK`:

| Mensaje |
|---|
| `Pago registrado con {n} descuento(s)` |
| `Pago actualizado con {n} descuento(s)` |
| `Pago ya registrado sin cambios, obviado` |

Si a un mensaje `OK` se le agrega `Aviso: quedo pendiente un paso posterior; puede reenviar el registro`, el pago quedó guardado y conviene reenviarlo.

Con `estado` = `ER`. Si hay varios errores de validación, llegan juntos separados por `;`.

| Mensaje | Qué revisar |
|---|---|
| `El campo {campo} es obligatorio` | Completar el campo |
| `El campo {campo} excede la longitud maxima de {n} caracteres` | Longitud del campo |
| `El elemento descuentos[{i}] esta vacio` | Línea de descuento nula |
| `tipoEntidadMedica '{valor}' no valido. Use 1 (compania medica) o 0 (medico)` | Valor enviado |
| `numeroComprobante '{valor}' no tiene el formato TIPO-SERIE-NUMERO` | Formato del comprobante |
| `flgEstado '{valor}' no corresponde a un pago; solo se acepta 6 (pagado)` | Enviar solo pagos |
| `fechaOperacion invalida: '{valor}'. Use el formato dd/MM/yyyy` | Formato de fecha |
| `fechaOperacion no puede ser una fecha futura` | Fecha de pago |
| `{campo} no puede ser negativo` | Monto |
| `{campo} admite como maximo 2 decimales` | Monto |
| `{campo} excede el valor maximo permitido` | Monto |
| `La suma de los descuentos ({suma}) no coincide con mtoDescuento ({valor})` | Detalle de descuentos |
| `Sede con codigo '{codigo}' no encontrada` | Código de sede |
| `Entidad medica con codigo '{codigo}' no encontrada` | Código de entidad |
| `No se encontro la factura en la liquidacion indicada` | Sede, entidad, liquidación y comprobante |
| `Hay mas de una produccion para el comprobante indicado` | Comunicar a SHM |
| `La factura esta en estado {estado}; no admite registro de pago` | El comprobante aún no está listo para pago |
| `La orden de pago de la factura no esta aprobada` | Aprobación de la orden en SHM |
| `Comprobante repetido en el envio` | Enviar el comprobante una sola vez |
| `Error inesperado al registrar el pago` | Reintentar; si persiste, comunicar a SHM |

Para la lógica de integración use el campo `estado`; el texto de `mensaje` es informativo y puede cambiar.

### 7.3 Rechazo de toda la llamada

No se procesa ningún registro.

| HTTP | Caso | Contenido de `errors` |
|---|---|---|
| 400 | Arreglo vacío | `La coleccion de pagos no puede estar vacia` |
| 400 | Más de 1000 registros | `El maximo es 1000 registros por llamada` |
| 400 | JSON mal formado o tipo de dato incorrecto | `El cuerpo de la solicitud no es un JSON valido: ...` |
| 500 | Error interno | `Revise el log del API` (comunicar a SHM) |

```json
{
  "isSuccess": false,
  "message": "Error de validacion.",
  "data": null,
  "errors": ["La coleccion de pagos no puede estar vacia"]
}
```

## 8. Pruebas de integración

1. Verificar la conexión con `GET /api/ProduccionInterface/test`.
2. Coordinar con SHM comprobantes de prueba incluidos en una orden de pago aprobada.
3. Probar como mínimo:

| Caso | Resultado esperado |
|---|---|
| Pago de una factura con descuentos y detracción | `OK`, pago registrado |
| Pago de un recibo por honorarios | `OK`, pago registrado |
| Reenvío idéntico | `OK`, obviado |
| Reenvío con datos corregidos | `OK`, pago actualizado |
| Suma de descuentos distinta de `mtoDescuento` | `ER` |
| Comprobante inexistente | `ER` |

Ejemplo de llamada, con la solicitud guardada en `pagos.json`:

```bash
curl -X POST "{urlBase}/api/ProduccionInterface/pagos" \
  -H "Content-Type: application/json" \
  --data-binary @pagos.json
```
