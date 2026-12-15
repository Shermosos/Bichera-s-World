# Bichera’s World

Juego de supervivencia en primera persona desarrollado en Unity como proyecto de DAM2. Recorre la ciudad a pie o en pickup, repón munición y elimina a los zombis de las cuatro rondas.

## Cómo jugar

1. Abre la carpeta del proyecto en **Unity 6000.6.0f1**.
2. Pulsa **Play** en Unity. El juego arranca en el menú principal.
3. Selecciona **Jugar**. El menú también incluye **Ajustes** para cambiar el volumen y **Créditos**.

## Controles a pie

| Control | Acción |
| --- | --- |
| **W A S D** | Moverte |
| **Ratón** | Mirar y apuntar |
| **Mayús** + movimiento | Correr mientras tengas resistencia |
| **Ctrl izquierdo** | Agacharte |
| **Espacio** | Saltar desde el suelo o impulsarte desde una pared |
| **Clic izquierdo** | Disparar. Puedes mantenerlo pulsado |
| **Clic derecho** | Lanzar un disparo de posesión |
| **U** | Recargar con las balas de reserva |
| **E** | Abrir una caja de munición cercana |
| **G** | Subir a una pickup conducible cercana |
| **H** | Cerrar la puerta de la pickup |
| **T** | Recargar |
| **Q** | Cambio de hombro |
| **P** o **Esc** | Pausar o reanudar |



Desde la pausa puedes continuar o volver al menú principal.

## Rondas y zombis

Sigue la indicación de rumbo y distancia del HUD hasta el **círculo amarillo** para activar la ronda. Una vez iniciada, el HUD muestra cuántos zombis quedan y la dirección del más cercano. Si un zombi alcanza al jugador, se reinicia la partida. Al superar la última ronda se muestran los créditos.

| Ronda | Zombis |
| --- | ---: |
| 1 | 20 |
| 2 | 20 |
| 3 | 20 |
| 4 | 30 |

Los zombis aparecen con una **barra de vida sobre la cabeza**. El primer disparo normal la deja a la mitad y el segundo los elimina. También puedes atropellarlos de frente con una pickup conducible.

Tienes **un disparo de posesión por ronda**. Si alcanza a un zombi, puedes controlarlo durante **20 segundos**. Muévelo con **W A S D**, mira con el ratón y ataca con **clic izquierdo**. Pulsa **R** para salir del control antes de que termine el tiempo.

La **zombi chica** puede buscar una pickup libre y conducirla para perseguirte. Esquiva obstáculos, calcula rutas por las calles y puede subir bordillos bajos. Si es la última enemiga de la ronda, aparece marcada en rojo en el minimapa. Tiene dos puntos de vida como el resto: los disparos la dañan y, mientras conduce, pierde vida lentamente (aproximadamente un punto cada 15 segundos). Al bajarse deja de perderla.

Hay **100 peatones civiles** de diferentes aspectos, alturas y velocidades repartidos entre las distintas zonas de la ciudad. Siempre están en movimiento. Cuando aparecen los zombis, las mujeres gritan con **Screaming Girl** y los hombres con **Screaming Man**. Los civiles se reparten entre varios refugios y, si un zombi se acerca, cambian de ruta hacia otro refugio más alejado.

## Munición y cajas

Empiezas con **30 balas en el cargador y 20 en reserva**. Al recargar con **U**, se transfieren las balas disponibles de la reserva hasta llenar el cargador o agotarla. El HUD muestra ambas cantidades.

Hay **ocho cajas de munición** en la ciudad. Cuando estés cerca de una caja cerrada verás el aviso **«Pulsa E para abrir la caja»**. Al abrirla suena **Box Crash**, se rellenan el cargador y la reserva hasta sus límites y la tapa se cierra sola a los **dos segundos**. Puedes volver a usar la caja cuando se cierre.

## Pick - Up

Hay **seis pickups que puedes conducir**, con cinco acabados del paquete Pickup. Acércate a una y pulsa **G** cuando aparezca el aviso de montaje.

| Control al volante | Acción |
| --- | --- |
| **W / S** | Acelerar o dar marcha atrás |
| **A / D** | Girar |
| **Espacio** | Accionar el freno de mano |
| **R** | Cambiar la pista de la radio |
| **H** | Cerrar la puerta de la pickup |
| **G** | Bajar cuando haya espacio |

El HUD muestra el velocímetro mientras conduces. Los vehículos oxidados aparcados tienen alarmas que atraen zombis cercanos si les disparas o los golpeas con la pickup.

Las pickups conducibles usan físicas y pueden subir bordillos bajos. La zombi chica también usa estas camionetas para perseguirte; si te atropella, la partida se reinicia. Los vehículos oxidados son decorativos y no se conducen.

## Mapa e interfaz

El oeste de la ciudad tiene casas adosadas de **UK Terraced Houses FREE** y el este tiene casas independientes de **Houses Pack**. Las calles conectan ambas zonas y permiten recorrer el mapa a pie o en vehículo.

El **minimapa** está arriba a la derecha, debajo del temporizador de posesión. El norte queda arriba, la **flecha verde** indica tu posición y rumbo, y los **puntos amarillos** señalan las cajas de munición. El resto del HUD muestra la resistencia, la munición, la ronda y los avisos de interacción.

El minimapa muestra la posición sobre el plano de calles. Cuando solo queda la zombi chica de la ronda, también enseña su marcador rojo, incluso si va conduciendo.
