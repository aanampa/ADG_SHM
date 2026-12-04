# Req 08 — Diseño técnico: pago informado por HHMM

**Estado:** las 4 fases implementadas (sin probar contra Oracle ni con envío real de correos) · **Fecha:** 02/12/2026

> **Cambio posterior (02/12/2026):** no se usa el parámetro `SINCRONIZACION_PAGOS_CONSULTAR_SAP`. La consulta a SAP quedó **comentada en el código** (llamada del servicio, botón de Tesorería y atributos de las acciones). Las menciones al parámetro más abajo quedan sin efecto.

> Las pantallas leen el pago con una consulta propia (`GetDetallesPagoAsync`); `ProduccionRepository` no se modificó. En la orden de pago, el importe pagado y el botón "Ver pago" van en la celda de estado. La consulta de descuentos por lote se hará en la fase 2.

Base: [04_contexto_cambio.md](04_contexto_cambio.md). Contrato JSON: [02_estructura_api.md](02_estructura_api.md). Correo y pantallas: [05_diseno_notificacion_pantallas.md](05_diseno_notificacion_pantallas.md).

## 1. Resumen del cambio

HHMM pasa a ser la **única fuente** de los datos del pago. Se deja de consultar SAP, pero **el código ya desarrollado se conserva**, apagado por un parámetro, por si se necesita en el futuro.

| Hoy | Nuevo |
|---|---|
| El servicio de pagos consulta SAP y guarda `PAGO_*` | HHMM envía el pago al nuevo API |
| Tesorería puede "Sincronizar con SAP" | Se oculta |
| El servicio puede marcar la factura como pagada | La marca el API al recibir el pago |
| El correo y los portales no muestran importes | Muestran el detalle del pago y los descuentos |

```
HHMM ──> POST /api/ProduccionInterface/pagos
            │  guarda PAGO_* + descuentos
            │  factura -> FACTURA_PAGADA   (orden -> PAGADO si todas lo están)
            ▼
         Oracle <── SHM.AppServicioPagos ──> correo a la compañía
            ▲
            └── Portal Compañías · Portal Admin (Producción y Orden de Pago)
```

La liberación de pagos a SAP y la sincronización de bancos y cuentas **no cambian**.

## 2. Reglas de negocio

| # | Regla |
|---|---|
| 1 | `flgEstado = 6` significa pagado. Cualquier otro valor responde `ER` y no guarda nada |
| 2 | Factura en `FACTURA_ORDEN_PAGO` con su orden en `APROBADO`: se guarda el pago y pasa a `FACTURA_PAGADA` |
| 3 | Factura ya en `FACTURA_PAGADA`: se completan o actualizan los datos; el estado se mantiene |
| 4 | Cualquier otro estado: `ER` |
| 5 | Reenvío idéntico: se omite. Con diferencias: se reemplaza |
| 6 | Cuando todas las facturas de una orden están pagadas, la orden pasa a `PAGADO` |
| 7 | El correo se envía una vez. Una corrección posterior no lo reenvía; queda el envío manual |
| 8 | Las facturas con datos antiguos de SAP no se avisan por este proceso |
| 9 | No se anulan pagos: es un procedimiento excepcional, fuera del alcance |
| 10 | No hay pagos parciales: una factura tiene un solo pago |
| 11 | La bitácora no incluye importes |

## 3. Base de datos

Parche: `db/parches/patch_AAAAMMDD_pago_hhmm.sql`.

### 3.1 `SHM_PRODUCCION`

Se reutilizan `PAGO_ESTADO`, `PAGO_FECHA`, `PAGO_NUMERO_OPERACION`, `PAGO_BANCO` (banco de la cuenta de la compañía), `PAGO_CUENTA_DEPOSITO` (cuenta de la compañía donde se pagó), `PAGO_MONTO_PAGADO` y `PAGO_FECHA_NOTIFICACION`.

```sql
ALTER TABLE SHM_PRODUCCION ADD (
  PAGO_FLG_ESTADO       NUMBER(3),
  PAGO_MONTO_DESCUENTO  NUMBER(15,2),
  PAGO_NUMERO_RETENCION VARCHAR2(50),
  PAGO_MONTO_RETENCION  NUMBER(15,2)
);
```

`PAGO_FLG_ESTADO` solo lo llena el API: distingue un pago de HHMM de los datos antiguos de SAP.

### 3.2 Tabla nueva de descuentos

```sql
CREATE TABLE SHM_PRODUCCION_PAGO_DESCUENTO (
  ID_PRODUCCION_PAGO_DESCUENTO  NUMBER    NOT NULL,
  ID_PRODUCCION                 NUMBER    NOT NULL,
  ORDEN                         NUMBER(5) NOT NULL,
  TIPO_DESCUENTO                VARCHAR2(20),
  DESCRIPCION_DESCUENTO         VARCHAR2(300 CHAR),
  MTO_ITEM                      NUMBER(15,2),
  NUMERO_DOCUMENTO              VARCHAR2(50),
  GUID_REGISTRO                 VARCHAR2(100),
  ACTIVO                        NUMBER(1) DEFAULT 1 NOT NULL,
  ID_CREADOR                    NUMBER,
  FECHA_CREACION                DATE,
  ID_MODIFICADOR                NUMBER,
  FECHA_MODIFICACION            DATE,
  CONSTRAINT PK_SHM_PROD_PAGO_DSCTO PRIMARY KEY (ID_PRODUCCION_PAGO_DESCUENTO),
  CONSTRAINT FK_SHM_PROD_PAGO_DSCTO_01 FOREIGN KEY (ID_PRODUCCION) REFERENCES SHM_PRODUCCION (ID_PRODUCCION)
);

CREATE SEQUENCE SHM_PRODUCCION_PAGO_DSCTO_SEQ START WITH 1 INCREMENT BY 1 NOCACHE NOCYCLE;
CREATE INDEX IX_SHM_PROD_PAGO_DSCTO ON SHM_PRODUCCION_PAGO_DESCUENTO (ID_PRODUCCION);
```

Al reemplazar un pago, las líneas anteriores quedan con `ACTIVO = 0`. La cabecera se sobrescribe; lo recibido queda en el log.

## 4. API (`SHM.AppApiHonorarioMedico`)

### 4.1 Componentes

| Capa | Archivo | Tipo |
|---|---|---|
| Domain | `DTOs/PagoInterface/InterfacePagoDto.cs`, `InterfacePagoResultDto.cs` | Nuevo |
| Domain | `Entities/ProduccionPagoDescuento.cs`; 4 propiedades en `Produccion` | Nuevo / cambio |
| Domain | `Constants/EstadoPagoHhmm.cs` (`Pagado = 6`) | Nuevo |
| Domain | `IProduccionPagoRepository`, `IPagoInterfaceService` | Nuevo |
| Application | `Services/PagoInterfaceService.cs` | Nuevo |
| Infrastructure | `Repositories/ProduccionPagoRepository.cs` | Nuevo |
| Infrastructure | `ProduccionRepository`: leer las 4 columnas | Cambio |
| API | `Controllers/PagoInterfaceController.cs` | Nuevo |
| API | `Program.cs`: registrar lo nuevo, `IPagoBitacoraService` y `IPagoSincronizacionRepository` | Cambio |
| API | `SapInterfaceController`: `estado-pago-orden` y `actualizar-estado-pago-masivo` se conservan, pero responden que están deshabilitados mientras la consulta a SAP esté apagada | Cambio |

`PagoInterfaceController` usa `[Route("api/ProduccionInterface")]` **sin** `[ApiController]`, para responder los errores de JSON con el formato `ApiResponseDto`. Los DTOs de entrada tienen todas las propiedades anulables, de modo que un campo faltante sea `ER` solo en su registro. La forma de los DTOs es la del contrato JSON.

### 4.2 Interfaces

```csharp
public interface IPagoInterfaceService
{
    Task<InterfacePagoResultDto> RegistrarPagosAsync(IReadOnlyList<InterfacePagoDto> pagos, int idUsuario);
}

public interface IProduccionPagoRepository
{
    Task<List<FacturaPagoDto>> BuscarFacturaAsync(FiltroFacturaPagoDto filtro);

    /// Bloquea la factura, compara y guarda cabecera, estado y descuentos en una transacción.
    Task<ResultadoGuardarPago> GuardarAsync(PagoFacturaDto pago, int idUsuario); // Creado | Actualizado | SinCambios

    Task<List<ProduccionPagoDescuento>> GetDescuentosAsync(int idProduccion);
    Task<List<ProduccionPagoDescuento>> GetDescuentosAsync(IEnumerable<int> idsProduccion);
}
```

### 4.3 Proceso por registro

1. Normalizar: recortar textos; dividir `numeroComprobante` en tipo, serie y número; serie en mayúsculas; número sin ceros a la izquierda.
2. Validar obligatorios, longitudes, `flgEstado = 6`, montos (≥ 0, 2 decimales), `fechaOperacion` (`dd/MM/yyyy`, no futura) y suma de `mtoItem` igual a `mtoDescuento`.
3. Descartar un comprobante repetido en el mismo envío.
4. Resolver sede y entidad (sin crearlas si faltan).
5. Ubicar **una** factura y validar estado y orden (reglas 2 a 4).
6. Guardar en una transacción.
7. Bitácora: `PAGO_HHMM_REGISTRADO` o `PAGO_HHMM_ACTUALIZADO`; si cambió el estado, además `FACTURA_PAGADA`.
8. Revisar la orden: si no quedan facturas sin pagar, pasarla a `PAGADO` y registrarlo en la bitácora. Se revisa también en los obviados, para recuperar un intento fallido.

Cada registro tiene su propio `try/catch`. La bitácora no revierte el pago.

### 4.4 Consultas

```sql
-- Ubicar la factura
SELECT p.ID_PRODUCCION, p.GUID_REGISTRO, p.ESTADO
  FROM SHM_PRODUCCION p
 WHERE p.ID_SEDE             = :IdSede
   AND p.ID_ENTIDAD_MEDICA   = :IdEntidadMedica
   AND p.TIPO_ENTIDAD_MEDICA = :TipoEntidadMedica
   AND p.CODIGO_LIQUIDACION  = :CodigoLiquidacion
   AND p.NUMERO_LIQUIDACION  = :NumeroLiquidacion
   AND UPPER(TRIM(p.SERIE))  = :Serie
   AND LTRIM(TRIM(p.NUMERO), '0') = :NumeroSinCeros
   AND p.ACTIVO = 1
```

La orden de la factura se obtiene de `SHM_ORDEN_PAGO_PRODUCCION` y `SHM_ORDEN_PAGO` (activas).

**Guardar:** `SELECT ... FOR UPDATE` de la factura → comparar con lo guardado y sus descuentos activos → `UPDATE` de `PAGO_*` (`PAGO_ESTADO = 'PAGADO'`) y, si corresponde, `ESTADO = 'FACTURA_PAGADA'` → desactivar descuentos anteriores → insertar los nuevos → `COMMIT`. No se toca `PAGO_FECHA_NOTIFICACION`.

## 5. Servicio de pagos (`SHM.AppServicioPagos`)

Queda dedicado al **aviso de pago**.

| Elemento | Cambio |
|---|---|
| Consulta a SAP (`SincronizarAsync`) | Se conserva; solo se ejecuta si `SINCRONIZACION_PAGOS_CONSULTAR_SAP = S` |
| Marcado como pagada (`MarcarPagadasAsync`) | Se conserva, sin uso: lo hace el API (`SINCRONIZACION_PAGOS_MARCAR_PAGADA = N`) |
| Aviso (`NotificarAsync`) | Se mantiene; agrupa por compañía **y sede** (un correo por cada combinación). El envío manual es por factura |
| `Program.cs` y `appsettings.json` | Se mantiene la configuración de SAP |
| Fallo de la ejecución | Además de los casos actuales, cuando ningún aviso pendiente se pudo enviar |
| Textos de alerta y log | Hablar de "avisos de pago"; mencionar SAP solo si la consulta está encendida |

Nuevo criterio de facturas por avisar, en un método nuevo (el actual se conserva y se usa solo si la consulta a SAP está encendida):

```sql
WHERE p.ACTIVO = 1
  AND p.ESTADO = 'FACTURA_PAGADA'
  AND p.PAGO_FLG_ESTADO = 6
  AND p.PAGO_FECHA_NOTIFICACION IS NULL
  -- y p.PAGO_FECHA >= :Desde, si SINCRONIZACION_PAGOS_AVISO_DESDE tiene valor
```

| Parámetro | Situación |
|---|---|
| `SINCRONIZACION_PAGOS_ACTIVO`, `_INTERVALO_MIN`, `_HORA_INICIO`, `_HORA_FIN`, `_FALLAS_ALERTA`, `_EMAILS`, `_AVISO_DESDE` | Se mantienen |
| `SINCRONIZACION_PAGOS_AVISO_ACTIVO` | Debe quedar en `S` (el valor por defecto en el código es apagado) |
| `SINCRONIZACION_PAGOS_CONSULTAR_SAP` (**nuevo**) | `N`. Lo leen el servicio, el Portal Admin y el API |
| `SINCRONIZACION_PAGOS_MARCAR_PAGADA` | Debe quedar en `N` |
| `SINCRONIZACION_PAGOS_PAUSA_MS` | Solo aplica a la consulta a SAP |

## 6. Presentación del pago

Correo y pantallas usan las mismas dos tarjetas (comprobante y detalle de descuentos), cuya disposición está en [05_diseno_notificacion_pantallas.md](05_diseno_notificacion_pantallas.md). El cálculo es el siguiente:

| Bloque | Datos |
|---|---|
| Comprobante | Serie-número, fecha de emisión, sede, producción |
| **Factura:** importes | Subtotal + IGV = **Total** |
| (−) Detracción | La línea `DT` del detalle de descuentos. Si no aplica, 0 |
| (−) Descuentos | Las demás líneas: tipo, descripción, documento y monto |
| (−) Retención | Número y monto, si existe |
| **= Total pagado** | `PAGO_MONTO_PAGADO` |

**Recibo por honorarios:**

| Bloque | Datos |
|---|---|
| Monto | `MTO_SUBTOTAL` |
| (−) Impuesto a la renta | `MTO_RENTA` (puede ser 0) |
| (−) Descuentos | Las líneas informadas por HHMM |
| **= Total pagado** | `PAGO_MONTO_PAGADO` |

| Bloque común | Datos |
|---|---|
| Datos de la operación | Fecha; **banco / cuenta de depósito** de la compañía (`PAGO_BANCO`, `PAGO_CUENTA_DEPOSITO`) y número de operación. La compañía los ve en el portal y en el correo |

- Los valores se muestran **como están guardados**; no se recalcula el total pagado.
- La detracción llega como una línea (`tipoDescuento = "DT"`) dentro de los descuentos y está incluida en `mtoDescuento`. Se toma de ahí y **se resta una sola vez**: `MTO_DETRACCION` de la factura no se resta además.
- Control en facturas: `MTO_TOTAL − mtoDescuento − mtoRetencion = mtoPago`.
- Control en recibos por honorarios: `MTO_SUBTOTAL − MTO_RENTA − mtoDescuento = mtoPago`. La renta se toma de la factura y `mtoRetencion` **no se resta otra vez**; si llega, se muestra como dato del comprobante de retención.
- Si un control no cuadra, el pago **se registra igual** y se deja una advertencia en el log.
- El tipo se determina por `TIPO_COMPROBANTE` de la producción.
- Una factura con datos antiguos de SAP (sin `PAGO_FLG_ESTADO`) mantiene la vista actual: sin importes ni descuentos.
- Se crea una vista parcial por portal con este bloque, reutilizada donde corresponda.

## 7. Correo de notificación

| Elemento | Cambio |
|---|---|
| `PagoFactura.html` | Volver a la composición con importes; como base, `docs/requerimientos/06_notificacion_pago/version_con_importes/` |
| `EmailService` | Los bloques por factura incluyen descuentos y retención |
| `PagoPendienteNotificarDto` | Agregar retención, descuento total y lista de descuentos. El nombre de la sede (`NombreSede`) ya viene en la consulta |
| Encabezado | "Clínica {sede}" con `SHM_SEDE.NOMBRE` |
| `PagoSincronizacionRepository` | Nuevo criterio y carga de descuentos por lote |
| `AvisoPagoService` (envío manual) | Usa los mismos datos |

Con varias facturas de una compañía en la misma sede, el correo repite el bloque por factura y no suma monedas distintas. Los botones y colores mantienen el formato compatible con Outlook.

## 8. Portales

| Pantalla | Cambio |
|---|---|
| Compañías · `Facturas/Detalle` | La sección "Datos del Pago" muestra importes, descuentos, retención, total pagado, banco y cuenta de depósito (vuelve a mostrarse) |
| Admin · `Produccion/Detalle` | Sección nueva "Datos del Pago" (hoy solo tiene el botón de aviso) |
| Admin · `Tesoreria/Detalle` (orden de pago) | Botón "Ver pago" en cada factura con pago, que abre un **modal** con el detalle y los descuentos |
| Admin · `Tesoreria/Detalle` | Ocultar el botón "Sincronizar con SAP" mientras la consulta esté apagada; la acción `SincronizarPagoFacturas` se conserva y queda deshabilitada |

El modal se carga bajo demanda por el **GUID** de la factura. En el Portal de Compañías se valida, como hoy en el detalle, que la factura sea de la compañía del usuario.

Se mantienen el registro manual del pago en Tesorería y el botón "Enviar aviso de pago".

## 9. Pruebas

| # | Caso | Resultado esperado |
|---|---|---|
| 1 | Pago con `flgEstado` 6 sobre factura en orden aprobada | Datos y descuentos guardados; factura pagada |
| 2 | Última factura pendiente de la orden | La orden pasa a pagada |
| 3 | `flgEstado` distinto de 6 | `ER`; sin cambios |
| 4 | Orden sin aprobar, o factura en otro estado | `ER` |
| 5 | Reenvío idéntico / con diferencias | Obviado / actualizado; sin segundo correo |
| 6 | Suma de descuentos distinta; fecha inválida; campo faltante | `ER` solo en ese registro |
| 7 | Número con y sin ceros | Encuentra la misma factura |
| 8 | Falla al insertar un descuento | No se guarda nada ni cambia el estado |
| 9 | JSON mal formado; arreglo vacío; 1001 registros | HTTP 400 |
| 10 | Ejecución del servicio | Correo con detalle y descuentos; fecha de aviso registrada |
| 11 | Factura antigua pagada por SAP | No se avisa; vista sin cambios |
| 12 | Pantallas y modal | Mismos valores que la base de datos |
| 13 | Ambiente distinto de PROD | Correo a `EmailsDemo` |
| 14 | Consulta a SAP apagada | El servicio no llama a SAP; el botón no aparece; las operaciones del API responden deshabilitadas |

## 10. Plan de desarrollo

| Fase | Contenido |
|---|---|
| 1 | Parche de base de datos y API `/pagos` |
| 2 | Servicio de pagos y correo |
| 3 | Portales (Compañías, Producción, modal en Orden de Pago) |
| 4 | Apagado de la consulta a SAP, pruebas integrales y documentación (`API_ProduccionInterface.md`, manual e instalación) |

## 11. Despliegue

1. Detener el servicio de pagos.
2. Ejecutar el parche.
3. Publicar API, Portal Admin, Portal Compañías y servicio de pagos. El Portal Admin va junto, porque la plantilla del correo está en él.
4. Configurar los parámetros de la sección 5 e iniciar el servicio.
5. Entregar a HHMM el contrato [02_estructura_api.md](02_estructura_api.md).

No sobrescribir los `appsettings.json` del servidor.

## 12. Puntos por confirmar

No quedan puntos que impidan el desarrollo. Por verificar con datos reales de HHMM: en un recibo por honorarios, que la renta no venga repetida como línea de descuento.

**Resuelto:**
- La anulación de pagos queda fuera del alcance.
- No hay pagos parciales: una factura tiene un solo pago.
- Ajuste del 03/12/2026: se retiran `descripcionBancoDeposito` y `numeroCuentaDeposito`. `descripcionBanco` es el banco de la cuenta de la compañía y `numeroDeposito` es esa cuenta. Ambos opcionales. Ya no se registra el banco desde el que se paga ni un número de depósito aparte.
- La cuenta y el banco de depósito son datos de referencia: **no son obligatorios**.
- Los métodos de consulta de pagos a SAP **no se eliminan**; dejan de usarse y se apagan por parámetro.
- En facturas: Subtotal + IGV = Total; al total se le restan la detracción (ya calculada, incluida como línea de los descuentos) y los demás descuentos.
- En recibos por honorarios: monto − impuesto a la renta (puede ser 0) − descuentos.
