# Guía de instalación - Servicio de sincronización de pagos (SHM.ServicioPagos)

Instala en el servidor de aplicaciones un servicio de Windows que cada 30 minutos (de 7:00 a 20:00) consulta a SAP el estado de pago de las facturas y avisa por correo a las compañías médicas.

**Antes de empezar, tenga a mano:**
- La carpeta del paquete publicado (`ServicioPagos`) que entrega el desarrollador.
- Los datos de conexión que ya usa el Portal Administrativo (base de datos, SAP, correo).
- La cuenta de Windows con la que correrá el servicio (la define TI).

---

## 1. Base de datos

1. Conectarse a Oracle como `shm_dev` en el ambiente correspondiente.
2. Ejecutar el script `db/parches/patch_20261120_sincronizacion_pagos.sql`.
3. Al final deben salir dos resultados: **1 fila** (la columna nueva) y **10 filas** (los parámetros).

> Si el script indica `ORA-01430` en el primer `ALTER TABLE`, la columna ya existía: se puede ignorar.

## 2. Copiar el servicio

1. Crear la carpeta `C:\SHM\ServicioPagos` en el servidor de aplicaciones.
2. Copiar dentro todo el contenido de la carpeta `ServicioPagos` del paquete.

## 3. Configurar `appsettings.json`

Abrir `C:\SHM\ServicioPagos\appsettings.json` y reemplazar los valores que dicen `CAMBIAR` con los **mismos que tiene el `appsettings.json` del Portal Administrativo**:

| Sección | Qué copiar del Portal Administrativo |
|---------|--------------------------------------|
| `ConnectionStrings` → `OracleConnection` | Cadena de conexión a Oracle |
| `SmtpSettings` | Servidor de correo, usuario, clave y remitente |
| `SapApi` | URL, usuario y clave de SAP |
| `AppSettings` → `UrlPortalCompaniaMedica` | URL del Portal de Compañías Médicas (es el botón "Ver en el Portal" del correo) |
| `AppSettings` → `InstanceName` | `PROD` solo en producción. En pruebas o QA poner `DEV`, `TEST` o `QA` |
| `AppSettings` → `EmailsDemo` | Correos de prueba (separados por `;`) que reciben los avisos cuando `InstanceName` no es `PROD` |

## 4. Probarlo antes de instalarlo

1. Abrir una consola (CMD o PowerShell) **como administrador** y ejecutar:

```
cd C:\SHM\ServicioPagos
dotnet SHM.AppServicioPagos.dll
```

2. Esperar 30 segundos. Debe aparecer en pantalla `Sincronizacion de pagos: pendientes ...`.
3. Detenerlo con `Ctrl + C`.

Si aparece un error, revisar el archivo `C:\SHM\ServicioPagos\Logs\ServicioPagos_AAAAMMDD.txt` y los datos del paso 3.

## 5. Instalar el servicio de Windows

En una consola **como administrador** (cambiar `DOMINIO\cuenta` y la clave por los de la cuenta definida):

```
sc.exe create SHM.ServicioPagos binPath= "C:\SHM\ServicioPagos\SHM.AppServicioPagos.exe" start= delayed-auto obj= "DOMINIO\cuenta" password= "CLAVE" DisplayName= "SHM - Sincronizacion de pagos"
sc.exe description SHM.ServicioPagos "Consulta a SAP el estado de pago de las facturas y avisa a las companias medicas"
sc.exe failure SHM.ServicioPagos reset= 86400 actions= restart/60000/restart/60000/restart/60000
```

> Los espacios después de cada `=` son obligatorios.

La cuenta debe tener:
- Permiso **"Iniciar sesión como servicio"**.
- Permiso de escritura en `C:\SHM\ServicioPagos` (para el log; si no lo tiene, escribe en `C:\ProgramData\SHM\ServicioPagos\Logs`).
- Acceso de red a Oracle, a SAP y al servidor de correo.

## 6. Iniciar el servicio

```
sc.exe start SHM.ServicioPagos
```

Verificar que figure **En ejecución** en `services.msc` y que el log (`C:\SHM\ServicioPagos\Logs\`) muestre `SHM.ServicioPagos iniciado`.

### Dónde está el log

| Qué | Dónde |
|-----|-------|
| Log del servicio | `C:\SHM\ServicioPagos\Logs\ServicioPagos_AAAAMMDD.txt` (uno por día, se conservan 30 días) |
| Log alterno | `C:\ProgramData\SHM\ServicioPagos\Logs\`. Se usa **solo si la cuenta del servicio no puede escribir** en la carpeta anterior |
| Errores internos del log | `C:\SHM\ServicioPagos\Logs\internal-nlog.txt` |

Lo primero que escribe el servicio al arrancar son las líneas `Iniciando SHM.ServicioPagos...` y `Carpeta de logs: ...`, que indican en qué carpeta está escribiendo. En cada ciclo (cada 30 minutos) escribe los parámetros con los que trabaja y un resumen de lo que hizo.

**Si no aparece ningún log:**
1. Revisar que la cuenta del servicio tenga permiso de escritura en `C:\SHM\ServicioPagos` (si no lo tiene, el log queda en `C:\ProgramData\SHM\ServicioPagos\Logs\`).
2. Revisar el **Visor de eventos de Windows** (Registros de Windows → Aplicación): ahí quedan los errores de arranque del servicio.
3. Confirmar que existe el archivo `nlog.config` en la carpeta del servicio. Si falta, el servicio igual escribe su log con una configuración de emergencia y lo avisa en la primera línea.

## 7. Encender el aviso a las compañías (cuando se indique)

El servicio **nace con el aviso apagado**: sincroniza con SAP pero no envía correos. Para encenderlo, en Oracle:

```sql
-- 1. Fecha de salida: solo se avisan los pagos desde esta fecha
UPDATE SHM_PARAMETRO SET VALOR = '20/11/2026' WHERE CODIGO = 'SINCRONIZACION_PAGOS_AVISO_DESDE';

-- 2. Encender el aviso
UPDATE SHM_PARAMETRO SET VALOR = 'S' WHERE CODIGO = 'SINCRONIZACION_PAGOS_AVISO_ACTIVO';

COMMIT;
```

(Cambiar `20/11/2026` por la fecha de salida. Formato `dd/MM/yyyy`.)

Los cambios en los parámetros se toman en la siguiente ejecución, **sin reiniciar el servicio**.

## 8. Encender el marcado automático de facturas pagadas (cuando se indique)

El servicio también **nace con el marcado automático apagado**. Encendido, cada factura que SAP informa como `PAGADA` pasa a **Factura Pagada** en SHM, sin esperar a las demás facturas de su orden. La orden pasa a **Pagado** cuando todas sus facturas están pagadas. Cada cambio queda en la bitácora con el usuario "Sistema".

```sql
UPDATE SHM_PARAMETRO SET VALOR = 'S' WHERE CODIGO = 'SINCRONIZACION_PAGOS_MARCAR_PAGADA';
COMMIT;
```

Para apagarlo, poner `'N'`. Las facturas ya marcadas no se revierten.

---

## Operación diaria

| Quiero... | Cómo |
|-----------|------|
| Ver que funciona | Revisar el log `C:\SHM\ServicioPagos\Logs\ServicioPagos_AAAAMMDD.txt` |
| Apagar el proceso | `UPDATE SHM_PARAMETRO SET VALOR = 'N' WHERE CODIGO = 'SINCRONIZACION_PAGOS_ACTIVO'; COMMIT;` |
| Apagar solo los correos a las compañías | `UPDATE SHM_PARAMETRO SET VALOR = 'N' WHERE CODIGO = 'SINCRONIZACION_PAGOS_AVISO_ACTIVO'; COMMIT;` |
| Cambiar el horario o el intervalo | Cambiar `SINCRONIZACION_PAGOS_HORA_INICIO`, `..._HORA_FIN` o `..._INTERVALO_MIN` |
| Cambiar a quién se avisa cuando falla | Cambiar `SINCRONIZACION_PAGOS_EMAILS` (correos separados por `;`) |
| Detener / iniciar el servicio | `sc.exe stop SHM.ServicioPagos` / `sc.exe start SHM.ServicioPagos` |

## Actualizar a una nueva versión

1. `sc.exe stop SHM.ServicioPagos`
2. Copiar los archivos nuevos sobre `C:\SHM\ServicioPagos` **sin reemplazar `appsettings.json`**.
3. `sc.exe start SHM.ServicioPagos`

## Desinstalar

```
sc.exe stop SHM.ServicioPagos
sc.exe delete SHM.ServicioPagos
```

---

## Para el desarrollador: generar el paquete

Desde la carpeta `src` del repositorio:

```
dotnet publish SHM.AppServicioPagos/SHM.AppServicioPagos.csproj -c Release -o ServicioPagos
```

Entregar la carpeta `ServicioPagos` generada. El servidor necesita el runtime de .NET 8, el mismo que usan los portales.

---

## Ambientes de prueba: avisos a correos demo

Para que en pruebas o QA **no lleguen correos a las compañías reales**, el servicio revisa `AppSettings:InstanceName` en su `appsettings.json`:

| `InstanceName` | A quién se envía el aviso de pago |
|----------------|-----------------------------------|
| `PROD` | A los usuarios y contactos de la compañía |
| Cualquier otro valor (`DEV`, `TEST`, `QA`, vacío, error de escritura) | Solo a los correos de `AppSettings:EmailsDemo` |

En pruebas el correo sale con el asunto **[PRUEBA] ...** y una franja amarilla que dice a quién habría llegado.

- Si `EmailsDemo` está vacío o sin correos válidos, el aviso **no se envía** y la factura queda pendiente.
- Al arrancar, el log indica el ambiente y si los avisos son reales o a correos demo.
- En producción, `InstanceName` debe decir exactamente `PROD`.
- Lo mismo se aplica al marcar la factura como avisada: en pruebas también queda marcada, para que no se reenvíe en cada ciclo.
