# Entrenate

Entrenate es una aplicación web mobile-first para entrenamientos de fuerza e hipertrofia. Permite planificar rutinas, registrar series durante una sesión y consultar el historial y el progreso desde el celular.

**Entrenate Coach** usa el historial y el contexto del usuario para explicar su progreso y orientar decisiones de entrenamiento. Las reglas del dominio generan las recomendaciones; el modelo de lenguaje las comunica en una conversación. Los cambios propuestos requieren confirmación antes de guardarse.

## Funcionalidades

- Crear rutinas y registrar sesiones guiadas o libres.
- Registrar peso, repeticiones y RIR (repeticiones en reserva) por serie.
- Consultar sesiones anteriores, actividad y evolución del rendimiento.
- Conversar con el Coach sobre el entrenamiento y el progreso.

## Arquitectura y stack

| Directorio | Responsabilidad |
| --- | --- |
| [`frontend/`](frontend/) | Interfaz mobile-first con Next.js (App Router), React, TypeScript y Tailwind CSS. |
| [`backend/`](backend/) | API REST con ASP.NET Core (.NET 10), EF Core y PostgreSQL. Arquitectura por capas: Domain, Application, Infrastructure y API. Autenticación con Identity y JWT. |
| [`docs/`](docs/) | Documentación de producto, diseño y arquitectura. |

GitHub Actions construye la imagen Docker del backend y verifica las migraciones sobre PostgreSQL con TLS, el arranque de la API y la persistencia tras reiniciar el contenedor.

## Documentación

- [Visión y alcance del producto](PRODUCT.md)
- [Entrenate Coach: diseño y roadmap](docs/coach.md)
- [Estado del proyecto](docs/PROJECT-STATUS.md)
