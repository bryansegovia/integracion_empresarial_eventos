# NeivoFlow

NeivoFlow es un proyecto personal de integración empresarial. Simula cómo un pedido, una solicitud de factura u otro evento llega a los servicios que lo necesitan y permite seguir cada entrega desde una consola web.

![Resumen de NeivoFlow con métricas de eventos simulados](docs/media/overview.webp)

## Qué demuestra

- **Enrutamiento asíncrono.** Un evento puede generar entregas independientes para inventario, facturación y logística.
- **Idempotencia y persistencia.** Las solicitudes duplicadas se identifican antes de generar nuevas entregas. PostgreSQL conserva el estado y el patrón Outbox permite publicar el trabajo pendiente.
- **Trazabilidad de fallos.** La consola muestra estados e intentos de entrega. Una factura rechazada puede pasar a Dead Letter para que se inspeccione el error.
- **Demo guiada.** Un invitado puede simular pedidos, comprobar duplicados y filtrar una factura fallida dentro de una sesión temporal.

## Arquitectura

```mermaid
flowchart LR
    Source["Origen o simulador"] --> API["API ASP.NET Core"]
    API --> DB["PostgreSQL: eventos y Outbox"]
    DB --> Publisher["Publicador Outbox"]
    Publisher --> Broker["RabbitMQ"]
    Broker --> Worker["Procesador de entregas"]
    Worker --> Services["Inventario, facturación y logística simulados"]
    Worker --> DB
    Broker --> DLQ["Dead Letter"]
    Panel["Consola React"] --> API
```

La consola usa React, TypeScript y SignalR. Los servicios se ejecutan con Docker Compose. La verificación automatizada incluye pruebas .NET y recorridos de navegador con Playwright.

## Demostración

| Captura | Qué muestra |
| --- | --- |
| [Acceso](docs/media/login.webp) | Entrada a la consola y al recorrido de invitado. |
| [Resumen](docs/media/overview.webp) | Métricas, estados y eventos recientes de la simulación. |
| [Factura rechazada](docs/media/failed-invoice.webp) | Destino, estado e intento de entrega con respuesta HTTP 422. |

Este repositorio documenta un caso de estudio. Los eventos, las cifras de las capturas y los servicios de destino pertenecen a la simulación.

[Ver el recorrido grabado de invitado](docs/media/guest-demo.webm).
