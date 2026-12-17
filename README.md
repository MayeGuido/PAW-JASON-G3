# Jason

Jason reúne contenido de varios sitios en una sola aplicación web. Lee fuentes en JSON, XML/RSS y HTML, y convierte sus respuestas en fichas que se pueden explorar, guardar y compartir. Los archivos usan el formato JSON común 1.0 para intercambiar contenido con aplicaciones de otros grupos.

Proyecto final de **SC-701 · Programación Avanzada Web · Grupo 3**.

## Qué se puede hacer

- **Visitante:** explorar el contenido y filtrarlo por tipo. Si todavía no hay fichas guardadas, la pantalla muestra las fichas de las fuentes.
- **Usuario:** guardar fichas, descargar una o todas como JSON e importar archivos compatibles. La importación ofrece una vista previa con lo que se agregaría o reemplazaría.
- **Admin:** agregar o eliminar fuentes, asignar roles y administrar las claves de las fuentes desde Configuración. Las claves se guardan cifradas y el exportador excluye las credenciales del archivo compartido.

También se pueden traducir fichas al español, escucharlas y usar comandos de voz. El mapa 3D muestra la ubicación de las fuentes y distingue las que llegaron de otros grupos.

## Tecnologías

- **ASP.NET Core 8** para la web MVC con Razor y la API REST.
- **SQL Server y Entity Framework Core** para el acceso a los datos. **ASP.NET Core Identity y JWT** para autenticación y roles.
- **Globe.gl sobre Three.js** para el globo 3D, **IP-API** para ubicar las fuentes y **SignalR** para avisar cuando cambia el catálogo.
- **Web Speech API** para lectura en voz alta y comandos de voz. **MyMemory** para traducción.

## Estructura

- `Jason.Web` contiene las pantallas, la navegación y las funciones del navegador.
- `Jason.API` contiene los endpoints, permisos y servicios de fuentes, importación y exportación.
- `Jason.DataAccess` contiene los repositorios y la conexión con SQL Server.
- `Jason.Models` contiene modelos, DTOs y clases del formato de intercambio.
- `Jason.Tests` contiene las pruebas automáticas.
- `Database` y `docs` contienen los scripts SQL y la documentación técnica.

## Integrantes

- Mayeli Caballero Guido
- Farid Araujo
- Fabián Ramírez
- Andrey Sánchez Delgado
