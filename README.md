# BRASA · Kebab Restaurant VR — Sistemes de Locomoció i Interacció en Realitat Virtual

Projecte de realitat virtual desenvolupat amb **Unity 6.3 LTS (`6000.3.24f1`)**, **Universal Render Pipeline (URP)**, **OpenXR (`1.19.0`)** i **XR Interaction Toolkit (`3.3.2`)** per a visors **Meta Quest 3 / Quest 3S**.

---

## 1. Dades del projecte i autoria

- **Títol del projecte:** BRASA — Kebab Restaurant VR & Banc d'Experimentació de Locomoció VR
- **Autors:** Arnau Esquís i Zoran (`Arnau i Zoran`)
- **Versió de Unity:** `6000.3.24f1` (Unity 6.3 LTS)
- **Paquets XR principals:**
  - `com.unity.xr.interaction.toolkit`: `3.3.2`
  - `com.unity.xr.openxr`: `1.19.0`
  - `com.unity.xr.core-utils`: `2.5.3`
  - `com.unity.inputsystem`: `1.20.0`
- **Escenes del projecte:**
  1. **[`Assets/Kebab/Scenes/Restaurant.unity`](Assets/Kebab/Scenes/Restaurant.unity) (Joc principal — Restaurant BRASA):** Utilitza **exclusivament el sistema oficial de teletransportació d'XR Interaction Toolkit** (`TeleportationProvider`, `TeleportationArea`, `TeleportationAnchor` i `XRRayInteractor`), **sense moviment continu, sense gir artificial (`Snap`/`Continuous Turn`) i sense vinyeta**, prioritzant la màxima comoditat postural i zero cinetosi mentre el jugador cuina i atén el taulell, combinat amb interacció directa d'objectes (`XRDirectInteractor` + `XRGrabInteractable`).
  2. **[`Assets/Kebab/Scenes/Testing.unity`](Assets/Kebab/Scenes/Testing.unity) (Escena d'experimentació — Activitat pràctica de Sistemes de Locomoció):** Conté tots els elements arquitectònics i físics demanats a l'activitat (plataformes a diferents altures, rampes, circuit d'obstacles, porta amb `HingeJoint` i trampolí elàstic) i tots els sistemes de locomoció oficials d'XRI 3.x (`ContinuousMoveProvider` + `TunnelingVignetteController`, `SnapTurnProvider`, `ContinuousTurnProvider`, `TeleportationArea` i `TeleportationAnchor`).

---

## 2. Disseny i construcció de l'escena de proves (`Testing.unity`)

L'escena [`Assets/Kebab/Scenes/Testing.unity`](Assets/Kebab/Scenes/Testing.unity) és un recinte de **16 × 16 m** dissenyat per posar a prova tant el desplaçament físic com totes les modalitats de locomoció virtual:

![Vista general de l'escena de locomoció Testing.unity](Documentation/Sprint2_Evidencies/01_Escena_Completa_Locomocio.png)

### Elements construïts a l'escena
1. **Diverses plataformes situades a diferents altures:**
   - **Plataforma 01 · Baixa (`y = 0,60 m`):** Plataforma de fusta de roure amb pilars i un `TeleportationAnchor` superior.
   - **Plataforma 02 · Mitjana (`y = 1,20 m`):** Plataforma d'acer inoxidable habilitada amb una superfície `TeleportationArea`.
   - **Plataforma 03 · Alta Mirador (`y = 1,80 m`):** Plataforma superior amb barana de seguretat i un `TeleportationAnchor` orientat cap al circuit (`yaw = 180°`).
2. **Rampes per accedir a les plataformes elevades:**
   - **Rampa 01 (`0,00 m → 0,60 m`)**, **Rampa 02 (`0,60 m → 1,20 m`)** i **Rampa 03 (`1,20 m → 1,80 m`)**, equipades amb `BoxCollider` inclinat i voreres laterals guia perquè el `CharacterController` hi pugui pujar i baixar de manera fluida amb el moviment continu i el `GravityProvider`.
3. **Obstacles de desplaçament:**
   - **Murs de slalom (`Obstacle 01` i `Obstacle 02`)**, **Barrera baixa (`0,50 m`)** i **Pilar de bloqueig de raycast**, sense components de teleportació per obligar el jugador a esquivar-los caminant, girar o buscar angles vàlids de teletransport.
4. **Porta física amb punt de rotació mitjançant `HingeJoint`:**
   - Bastiment fix amb `Rigidbody (isKinematic = true)` connectat a la fulla mòbil (`Fulla Porta · HingeJoint`) mitjançant un component **`HingeJoint`** configurat sobre l'eix vertical (`axis = (0, 1, 0)`), amb límits d'obertura de **`-95°` a `+95°`** i ressort d'amortiment (`useSpring = true`, `spring = 3.0`, `damper = 0.85`). Es pot obrir tant empenyent-la amb el `CharacterController` com agafant la maneta amb `XRGrabInteractable`.
5. **Trampolí / plataforma elàstica (`ElasticTrampolinePlatform`):**
   - Situat davant la Plataforma Alta (`y = 1,80 m`). Incorpora un `BoxCollider` físic, un `BoxCollider (isTrigger = true)` de detecció i l'script [`Assets/Kebab/Scripts/ElasticTrampolinePlatform.cs`](Assets/Kebab/Scripts/ElasticTrampolinePlatform.cs). Quan el jugador hi entra en contacte, el coixí elàstic es comprimeix visualment i aplica un impuls parabòlic (`launchVerticalSpeed = 6,6 m/s`, `horizontalLaunchVelocity = (0, 0, 1,85) m/s`) que eleva el jugador fins al mirador superior.
6. **Banc de proves d'interacció (`XRGrabInteractable`):**
   - Dues taules amb objectes reals del restaurant (pa pita, ampolles de salsa blanca i vermella, safata i els nous **models 3D de carn tallada de Pollo i de Carne**) per comprovar la convivència entre locomoció i manipulació d'objectes.

---

## 3. Explicació dels sistemes de locomoció implementats

Tota l'arquitectura segueix el sistema modern d'**XR Interaction Toolkit 3.x** basat en **`LocomotionMediator`** i **`XRBodyTransformer`**:

### 3.1. Arquitectures diferenciades: `Restaurant.unity` vs. `Testing.unity`

| Component XRI 3.x | `Restaurant.unity` (Joc Principal) | `Testing.unity` (Escena Activitat) | Funció principal |
| :--- | :---: | :---: | :--- |
| `InputActionManager` | ✅ Actiu | ✅ Actiu | Habilita l'asset `XRI Default Input Actions.inputactions`. |
| `XRBodyTransformer` + `LocomotionMediator` | ✅ Actiu | ✅ Actiu | Coordina i aplica les transformacions al `XROrigin`. |
| `TeleportationProvider` + `XRRayInteractor` | ✅ Actiu | ✅ Actiu | Teletransportació parabòlica filtrada per `InteractionLayerMask = Teleport`. |
| `TeleportationArea` + `TeleportationAnchor` | ✅ Actiu (1 Area + 4 Anchors) | ✅ Actiu (4 Areas + 4 Anchors) | Superfícies lliures i punts amb posició/orientació predeterminades. |
| `CharacterController` + `GravityProvider` | ❌ Desactivat | ✅ Actiu | Col·lisions físiques amb parets/portes, pujada de rampes i gravetat. |
| `ContinuousMoveProvider` | ❌ Desactivat | ✅ Actiu (Joystick esquerre) | Moviment continu a `2,65 m/s` relatiu a la `Main Camera`. |
| `TunnelingVignetteController` | ❌ Desactivat | ✅ Actiu (`Main Camera`) | Redueix el camp de visió perifèric (`apertureSize = 0,62`) durant el moviment. |
| `SnapTurnProvider` | ❌ Desactivat | ✅ Actiu per defecte (`45°`) | Gir discret de `45°` al joystick dret amb `debounceTime = 0,45 s`. |
| `ContinuousTurnProvider` | ❌ Desactivat | ⚙️ Configurat (`60°/s`, alternable) | Gir continu al joystick dret (desactivat per defecte per no solapar-se amb `SnapTurn`). |

---

### 3.2. Moviment continu i efecte de vinyeta (`ContinuousMoveProvider` + `TunnelingVignetteController`)

A [`Testing.unity`](Assets/Kebab/Scenes/Testing.unity), l'`XR Origin` incorpora:
- **`ContinuousMoveProvider`:** Configurat amb `moveSpeed = 2,65 m/s`, `enableStrafe = true`, `enableFly = false` i `forwardSource = Main Camera`. Llegeix el joystick del comandament esquerre (`<XRController>{LeftHand}/thumbstick`).
- **`CharacterController` + `GravityProvider`:** Amb `height = 1,60 m`, `radius = 0,24 m`, `slopeLimit = 45°` i `stepOffset = 0,25 m`, vinculat a l'`XRBodyTransformer` (`useCharacterControllerIfExists = true`). Això garanteix que el jugador puja i baixa les rampes, xoca contra els murs d'obstacles i empeny la porta amb `HingeJoint`.
- **`TunnelingVignetteController`:** Instanciat com a fill de la `Main Camera` amb la malla hemisfèrica oficial (`TunnelingVignetteHemisphere.fbx`) i el shader `VR/TunnelingVignette`. Està vinculat mitjançant `LocomotionVignetteProvider` al `ContinuousMoveProvider` i als sistemes de gir per tancar suaument la visió perifèrica quan l'usuari es desplaça.

![Moviment continu pujant per la rampa amb Tunneling Vignette activa](Documentation/Sprint2_Evidencies/02_ContinuousMove_Rampa_Vinyeta.png)

---

### 3.3. Sistemes de gir (`SnapTurnProvider` vs. `ContinuousTurnProvider`)

Al comandament dret (`<XRController>{RightHand}/thumbstick`) s'han configurat els dos proveïdors oficials de gir:
- **`SnapTurnProvider` (Actiu per defecte):** Configurat amb un angle de **`turnAmount = 45°`** i un temps de bloqueig entre girs de **`debounceTime = 0,45 s`** (`enableTurnLeftRight = true`, `enableTurnAround = false`). Cada inclinació del joystick produeix un únic gir instantani de 45° sense repetició descontrolada.
- **`ContinuousTurnProvider` (Configurat i llest per alternar a l'Inspector):** Configurat amb **`turnSpeed = 60°/s`**. Es deixa amb `enabled = false` per defecte perquè no actuïn dos sistemes de gir simultàniament sobre el mateix joystick; per provar el gir continu només cal desmarcar `SnapTurnProvider` i marcar `ContinuousTurnProvider` a l'Inspector de l'`XR Origin`.

![Plataformes, rampes i prova de gir Snap Turn vs Continuous Turn](Documentation/Sprint2_Evidencies/03_SnapTurn_vs_ContinuousTurn.png)

---

### 3.4. Sistemes de teleportació (`TeleportationArea` i `TeleportationAnchor`)

Implementats tant a [`Testing.unity`](Assets/Kebab/Scenes/Testing.unity) com a l'escena principal del joc [`Restaurant.unity`](Assets/Kebab/Scenes/Restaurant.unity):
- **`TeleportationProvider`:** Vinculat al `LocomotionMediator` de l'`XR Origin`.
- **`XRRayInteractor` + `XRInteractorLineVisual`:** Configurat amb trajectòria parabòlica (`LineType.ProjectileCurve`, `velocity = 7,2 m/s`, `acceleration = 9,81 m/s²`).
- **Separació per `InteractionLayerMask`:**
  - Capa `0` (`Default`): reservada per a `XRDirectInteractor` i `XRGrabInteractable` (agafar objectes).
  - Capa `1` (`Teleport`): assignada exclusivament als `XRRayInteractor` de teletransport, a les **`TeleportationArea`** i als **`TeleportationAnchor`**.
  - Qualsevol paret, rampa, obstacle o paviment sense component de teleportació fa que el raig es mostri en **vermell (invàlid/bloquejat)** i impedeix teletransportar-s'hi.
- **`TeleportationArea`:** Permet escollir qualsevol punt lliure dins de la superfície habilitada (`MatchOrientation.WorldSpaceUp`).
- **`TeleportationAnchor`:** Teletransporta el jugador al punt exacte de l'ancoratge (`AnchorDestination`) i n'ajusta l'orientació (`MatchOrientation.TargetUpAndForward`) segons la fletxa indicadora 3D.

![TeleportationArea i TeleportationAnchor amb raig vàlid verd i obstacle bloquejat en vermell](Documentation/Sprint2_Evidencies/04_TeleportationArea_i_Anchor.png)

#### Teletransport oficial XRI aplicat al joc principal (`Restaurant.unity`)
Al restaurant principal s'ha configurat el paviment com a `TeleportationArea` i s'han distribuït **4 `TeleportationAnchor`** als punts operatius clau (**Taulell Caixa**, **Rostidors Döner**, **Taula de Preparació** i **Entrada Client**), sense gir artificial ni moviment continu:

![Teletransport oficial XRI a Restaurant.unity davant dels rostidors i les cubetes de carn tallada](Documentation/Sprint2_Evidencies/07_Restaurant_Teleport_Oficial_XRI.png)

---

## 4. Evidències dels elements físics i d'interacció a l'escena

### 4.1. Porta amb `HingeJoint` i circuit d'obstacles
La porta gira físicament al voltant de l'eix de la frontissa esquerra quan el jugador l'empeny durant el desplaçament continu o l'estira amb el comandament VR, respectant els límits de `-95°` a `+95°`:

![Porta física amb HingeJoint oberta i circuit d'obstacles](Documentation/Sprint2_Evidencies/05_Porta_HingeJoint_i_Obstacles.png)

### 4.2. Trampolí / plataforma elàstica
En entrar en contacte amb el coixí blau i daurat del trampolí, s'activa `ElasticTrampolinePlatform`, comprimint la superfície i impulsant el jugador fins a la Plataforma Alta (`y = 1,80 m`):

![Trampolí elàstic impulsant el jugador cap a la plataforma alta](Documentation/Sprint2_Evidencies/06_Trampoli_Plataforma_Elastica.png)

### 4.3. Interacció Grab & Drop amb els models 3D de carn tallada (Pollo i Carne) i ingredients
Comprovació d'`XRDirectInteractor` i `XRGrabInteractable` agafant el pa pita i deixant-lo caure amb física `ContinuousDynamic` al costat dels models 3D de carn tallada de pollastre i de vedella:

| Agafar objecte (`XRGrabInteractable`) | Deixar objecte amb física (`PhysX`) |
| :---: | :---: |
| ![Prova Grab VR](Documentation/Sprint2_Evidencies/08_Grab_Drop_CarnTallada_VR.png) | ![Prova Drop VR](Documentation/Sprint2_Evidencies/03_Drop.png) |

---

## 5. Valoració comparativa dels sistemes de locomoció i comoditat

Després de provar i comparar totes les modalitats implementades a `Testing.unity` i a `Restaurant.unity`, es presenta la valoració comparativa segons els criteris de l'activitat:

| Sistema de locomoció | Facilitat d'aprenentatge i ús | Precisió del moviment | Comoditat postural | Mareig / Cinetosi | Situacions més adequades |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Moviment continu SENSE vinyeta** (`ContinuousMoveProvider`) | **Molt alta:** Control idèntic al dels videojocs tradicionals amb el joystick esquerre. | **Molt alta:** Permet ajustar la posició centímetre a centímetre, pujar rampes i empenyer la porta amb `HingeJoint`. | **Baixa – Mitjana:** L'acceleració òptica perifèrica sense moviment físic real cansa en sessions llargues. | **Alt risc de mareig:** El conflicte vestíbul-visual és màxim, especialment en pujar rampes o frenar. | Jugadors amb molta experiència en VR, exploració lliure amb desnivells o rampes contínues. |
| **Moviment continu AMB vinyeta** (`ContinuousMove` + `TunnelingVignetteController`) | **Molt alta:** El mateix control intuïtiu amb joystick, amb transició visual automàtica. | **Alta:** Manté tota la precisió espacial al centre del camp de visió. | **Mitjana – Alta:** La reducció perifèrica (`apertureSize = 0,62`) disminueix notablement la fatiga visual. | **Baix – Moderat:** L'oclusió del flux òptic perifèric redueix dràsticament la sensació de mareig. | Desplaçament continu en jocs d'acció o circuits amb rampes i obstacles per a usuaris sensibles. |
| **Gir per intervals** (`SnapTurnProvider` a `45°`) | **Alta:** Un toc sec al joystick dret gira exactament 45° sense repetició contínua (`debounce = 0,45 s`). | **Mitjana – Alta:** Suficient per encarar passadissos i taules, tot i que en increments fixos. | **Molt alta:** Evita l'escombrat visual continu de l'horitzó. | **Molt baix:** Al no haver-hi rotació òptica sostinguda, gairebé no provoca desorientació. | Gir estàndard recomanat quan es juga assegut o amb espai físic limitat. |
| **Gir continu** (`ContinuousTurnProvider` a `60°/s`) | **Alta:** Familiar amb comandament, però requereix deixar anar el joystick al moment exacte. | **Alta:** Permet aturar-se en qualsevol angle exacte (`0°–360°`). | **Baixa:** La rotació contínua del món al voltant dels ulls és el moviment més agressiu en VR. | **Molt alt:** És el sistema que genera més mareig i desorientació vestibular. | Només recomanable com a opció avançada desactivada per defecte (tal com s'ha deixat a l'`XR Origin`). |
| **Teleportation Area** (`TeleportationArea` + `XRRayInteractor`) | **Alta:** Apuntar amb la paràbola verda i deixar anar per desplaçar-se a qualsevol punt vàlid. | **Alta en superfície plana:** El jugador tria lliurement on vol aterrar dins la zona habilitada. | **Excel·lent:** El desplaçament instantani elimina per complet el flux òptic continu. | **Nul (Zero mareig):** No hi ha discrepància d'acceleració entre l'oïda interna i la vista. | Desplaçament general per sales àmplies i passadissos, com el menjador i la cuina del nostre restaurant. |
| **Teleportation Anchor** (`TeleportationAnchor` + `TargetUpAndForward`) | **Molt alta:** Només cal apuntar a l'anell daurat; el sistema centra i orienta el jugador automàticament. | **Màxima en punts clau:** Col·loca i encara el jugador exactament davant de l'estació o plataforma. | **Excel·lent:** El jugador aterra sempre ben posicionat i mirant cap a la zona d'interès. | **Nul (Zero mareig):** Transició neta i previsible sense cap moviment de càmera forçat. | **Ideal per a estacions de treball fixes** (rostidors de döner, caixa/TPV, taula de tall, plataformes elevades). |

### Conclusió i decisió de disseny per al nostre joc (`Restaurant.unity`)
A partir de la comparativa anterior, hem determinat que per al joc principal **[`Restaurant.unity`](Assets/Kebab/Scenes/Restaurant.unity)** la configuració òptima és **utilitzar exclusivament el sistema oficial de teletransportació d'XR Interaction Toolkit (`TeleportationArea` al paviment + `TeleportationAnchor` a les estacions de cuina i taulell) combinat amb el gir físic natural del cos (*room-scale*), sense moviment continu, sense gir artificial i sense vinyeta**:
1. **Zero mareig (0% cinetosi):** En un joc de cuina VR on el jugador ha de manipular aliments amb precisió (`XRGrabInteractable`), eliminar el moviment i el gir continus garanteix una comoditat total fins i tot en sessions llargues.
2. **Màxima rapidesa i precisió a les estacions de treball:** Els `TeleportationAnchor` situen el jugador a la distància i orientació exactes davant dels rostidors de döner, la taula de tall i el TPV amb un sol clic, mentre que la `TeleportationArea` permet moure's lliurement per la resta del local.

---

## 6. Com executar i regenerar les escenes i proves a Unity

El projecte inclou un menú d'editor automatitzat a la barra superior de Unity (**`BRASA`**):
- **`BRASA → 01 · Regenerar restaurant original`**: Reconstrueix l'escena `Restaurant.unity`.
- **`BRASA → 06 · Activar teletransport oficial XRI i Grab al restaurant`**: Configura `TeleportationProvider`, `XRRayInteractor`, `TeleportationArea` i els 4 `TeleportationAnchor` oficials a `Restaurant.unity` (sense moviment continu ni gir artificial).
- **`BRASA → 07 · Crear escena Testing (Locomoció VR + Interaccions)`**: Construeix l'escena `Testing.unity` amb les 3 plataformes, 3 rampes, obstacles, porta amb `HingeJoint`, trampolí elàstic i tots els proveïdors de locomoció d'XRI 3.x.
- **`BRASA → 08 · Provar Sistemes de Locomoció i exportar evidències`**: Executa la bateria automatitzada de proves físiques i de locomoció i exporta totes les captures i l'informe [`Documentation/Sprint2_Evidencies/Testing_Report.txt`](Documentation/Sprint2_Evidencies/Testing_Report.txt).
- **`BRASA → 09 · Generar models 3D de carn tallada (Pollo i Carne)`**: Genera les malles 3D, textures, materials, prefabs i fitxers `.obj` de la carn tallada de pollastre i vedella.
