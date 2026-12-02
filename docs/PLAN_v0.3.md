# Plan v0.3: "que dé miedo de verdad"

Objetivo: pasar de un recorrido donde solo se camina a un survival horror con laberintos, misiones por nivel, zombis que cazan, sustos y sonido real. Cada fase termina con prueba automática, commit, ejecutable y capturas.

## Problemas actuales (confirmados en código)
- Con la linterna encendida no hay amenaza: El Ardiente solo existe en la oscuridad y la cordura solo baja sin luz.
- Los Colgados no matan; las caras y la sombra no hacen nada.
- Los niveles son cuevas abiertas sin estructura; no hay puertas ni zonas bloqueadas.
- No hay objetivos: el jugador no sabe qué hacer ni a dónde ir.
- El audio es sintetizado por código (pasos y gemidos poco creíbles).
- Los enemigos se mueven en línea recta y atraviesan paredes (sin NavMesh).

## Fase 1: Laberintos con orden
- Generador nuevo `MazeCarver` (backtracker recursivo sobre una cuadrícula gruesa): pasillos de 1 celda, cruces, callejones sin salida y ~10 % de bucles para que haya rutas alternativas.
- Cada nivel se divide en 2-3 **zonas** separadas por **rejas de hierro** o **derrumbes** que se abren al cumplir la misión.
- Salas en los cruces importantes (osarios, capillas) y **nichos** en las paredes para esconderse (C).
- Se conservan las zonas del GDD: agua en la galería inundada, techo bajo en el pasaje estrecho, salas en Flamel y El Fondo.
- La trampilla queda siempre detrás de la última reja: no se puede bajar sin completar el nivel.

## Fase 2: Misiones por nivel + diario (Tab)
Diario con pestañas **Objetivos** (lista con casillas y "Nivel 2 de 6"), **Objetos** (llaves, piezas, aceite) y **Notas**. Mensaje al iniciar cada nivel con su objetivo.

| Nivel | Misión | Bloqueo que se abre |
|---|---|---|
| 1. Catacumbas superiores | "La entrada perdida": un derrumbe tapa la entrada. Encuentra 3 fragmentos del mapa de Papillon y la llave del guardián (en un osario lateral con un Colgado). Funciona como tutorial: luz, esconderse, interactuar. | Reja hacia la trampilla |
| 2. Cámara de Flamel | Encuentra 4 símbolos grabados en las paredes del laberinto (solo se leen con la linterna) que dan el orden de los discos. | Trampilla sellada (puzzle actual) |
| 3. Pasaje estrecho | Recupera la cámara de Benji. Al tomarla, el pasaje empieza a derrumbarse detrás de ti: gateo contrarreloj hasta la salida. | Derrumbe que persigue |
| 4. Galería inundada | Gira 3 válvulas para bajar el agua y abrir la compuerta. Zombis ahogados patrullan el agua. | Compuerta |
| 5. Niveles infernales | Un teléfono suena. Sigue el sonido hasta 3 teléfonos; cada llamada es una visión (susto) y un fragmento de la culpa de Scarlett. El Ardiente caza en esta zona. | Puerta "Lasciate ogne speranza" |
| 6. El Fondo | El Reflejo (jefe actual en 3 fases) y el ritual de la Piedra. | Victoria |

## Fase 3: Zombis que cazan (NavMesh)
- NavMesh horneado en tiempo de ejecución sobre la malla de cada nivel (`com.unity.ai.navigation` ya instalado).
- Máquina de estados del GDD §21: Patrulla → Investiga (ruido) → Persigue → Ataca → Busca → Patrulla.
- Detección por **cono de visión** (con línea de vista) y **ruido** (correr, chapotear, puertas).
- Tipos:
  - **Errante** (zombi masculino): patrulla los pasillos; la luz lo atrae.
  - **Ahogado** (galería inundada): bajo el agua, emerge si chapoteas cerca.
  - **El Ardiente**: cazador; la linterna solo lo frena unos segundos y, si lo alumbras de frente, apaga tu luz.
- Contacto = muerte con **cámara de muerte** (te agarra, sacudida, pantalla roja) → volver al checkpoint.
- Esconderte en un nicho hace que pierdan tu rastro.
- Menos aceite y menos bidones: hay que racionar la luz.

## Fase 4: Sustos y cámara
`ScareDirector`: elige sustos según tensión, con tiempo mínimo entre ellos y sin repetir lugar.
- Cara que se lanza a la cámara con grito.
- Colgado que cae frente a ti.
- La linterna muere y al volver hay alguien a dos metros.
- Pasos detrás que se detienen al voltear.
- Brazos que salen de la pared de huesos.
- Susurro al oído (audio 3D muy cerca).

Cámara: golpe de FOV y zoom en cada susto, inclinación, latido y visión cerrada con un enemigo cerca, cámara lenta breve al ser atrapado.

## Fase 5: Audio real
- Pasos por superficie (piedra, hueso, agua), respiración, gemidos y lamentos lejanos en 3D, gritos para sustos, música de persecución, ambiente de túnel.
- AudioMixer con reverberación de cueva y música que sube al ser perseguido.
- Fuentes: paquetes gratuitos de la Asset Store (abajo) + "Horror Sound Effects Library" de OpenGameArt (CC-BY 3.0, se acredita en CREDITS.md).

## Fase 6: Pulido y rúbrica
- "Reiniciar" en pausa, ejecutable nuevo, Release v0.3.0.
- `docs/DEFENSA.md`: cómo funciona cada sistema y preguntas probables para la defensa individual.

## Lo que necesita el usuario (Asset Store, gratis, mismo proceso que los zombis)
1. Horror Elements: efectos y ambientes de terror.
2. FREE Haunted Jump Scares: 21 sonidos de susto.
3. Free Horror Starter Pack: 12 pistas de música.

Add to My Assets → Package Manager → My Assets → Download → cerrar Unity.

## Orden y por qué
1 → 2 → 3 → 4 → 5 → 6. El laberinto define dónde van misiones, zombis y sustos; los zombis necesitan el NavMesh del laberinto; los sustos y el audio se ajustan al final sobre el juego ya armado. Las fases 1-3 no necesitan descargas.
