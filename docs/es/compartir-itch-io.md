# Compartir Ch'Mickair en itch.io

Decisión (cliente, 16/11/2026): versiones **descargables** para Mac y Windows, alojadas gratis en **itch.io**, página privada con enlace secreto. Sin versión de navegador por ahora: el juego es pesado (~560 MB comprimido) y la física de la vela usa varios núcleos, algo que el navegador gestiona mal.

## 1. Generar los archivos
```bash
tools/package_release.sh
```
Resultado en `build/release/`: `ChMickair-mac-<fecha>.zip` y `ChMickair-windows-<fecha>.zip`.

## 2. Crear la página (lo haces tú)
1. Crear una cuenta en itch.io (gratis). Claude no crea cuentas ni escribe contraseñas.
2. Panel → **Create new project**.
   - *Kind of project*: **Downloadable**.
   - *Pricing*: **No payments** (o «$0 or donate»).
   - *Uploads*: subir los dos .zip, marcar **macOS** en uno y **Windows** en el otro.
3. *Visibility & access*: **Restricted** (o Draft) → pestaña **Secret URL**: ese es el enlace para compartir.
4. Pegar el texto de presentación de abajo.

## 3. Texto de la página (ES)
**Ch'Mickair — Hike & Fly**
Simulador de vuelo libre en parapente: camina hasta el despegue, infla la vela, despega y aprovecha térmicas y viento de ladera en el Valle del Mickair.

- Física de vela realista (plegadas, barrenas, pérdida), meteorología simulada, boletín de vuelo.
- Gamas de velas Niko, Piej, Nanard (parakite) y Ch'Mick (acro), tienda, mochila y material.
- Teclado y ratón o mando. Français, English, Español.

**Instalación**
- *Mac*: descomprime y arrastra ChMickair a Aplicaciones. Primera apertura: **clic derecho → Abrir → Abrir** (la app no está firmada por Apple). Si macOS la sigue bloqueando: Ajustes del Sistema → Privacidad y seguridad → «Abrir igualmente».
- *Windows*: descomprime toda la carpeta y ejecuta **ChMickair.exe**. Si aparece «Windows protegió su PC»: **Más información → Ejecutar de todas formas** (la app no está firmada).

Configuración recomendada: Mac Apple Silicon o PC con tarjeta gráfica dedicada, 8 GB de memoria.

## Por qué «no firmada»
Firmar la app cuesta 99 $/año en Apple y un certificado de pago en Windows: fuera de presupuesto (0 €). Los avisos en la primera apertura son normales.

## 4. Versión y capturas (v1.0)
- Pantalla de título al iniciar: **Continuar** (lugar y monedas, si hay progreso), **Nueva partida**, **Ajustes**, **Créditos**, **Salir**. Idioma FR, EN, ES; abajo a la derecha, «v1.0 · fecha de compilación».
- El menú del juego (Esc) ofrece **Volver al título** (el progreso se guarda antes).
- Carga: la barra solo llega al 100 % cuando el valle está listo; un consejo se muestra al menos 3 s.
- Capturas: `docs/captures/menu/v20_titre_*.png` (título FR y ES, con y sin progreso, ajustes, créditos, «Empezar de nuevo», transición), `v20_chargement.png` (carga) y `v20_menu_jeu_pied.png` (menú Esc).
