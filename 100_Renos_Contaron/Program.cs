/*
 * Juego "100 RENOS CONTARON" - C# con Raylib-cs (v5)
 * 
 * Funcionalidades incluidas:
 * - PANTALLA INICIAL: Configuración e ingreso interactivo de nombres de los equipos
 * - GUÍA EN CONSOLA (CMD): Muestra en la consola de comandos la pregunta actual y sus 
 *   respuestas con puntajes para que el conductor/moderador se guíe fácilmente durante la partida.
 * - MODO NORMAL: Preguntas de cultura general mexicana con 5 respuestas y marcador de STRIKES
 * - TRANSICIÓN AUTOMÁTICA a la SECCIÓN RÁPIDA (Dinero Rápido) al alcanzar 200 puntos
 * - SECCIÓN RÁPIDA (Dinero Rápido) para 2 participantes:
 *     * Participante 1: 25 segundos para responder 5 preguntas
 *     * Participante 2: 30 segundos para responder las mismas 5 preguntas (con detección de duplicados)
 * - Meta combinada de 100 puntos entre ambos participantes para ganar la Sección Rápida
 * - Renderizado suave con fuente TTF personalizada y texturas responsivas
 * - Efectos de sonido integrados con fallback
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Raylib_cs;

namespace CienMexicanos
{
    class Program
    {
        // --- ESTADOS DEL JUEGO ---
        public enum ModoJuego
        {
            ConfiguracionNombres,
            Normal,
            SeccionRapida_Participante1,
            SeccionRapida_Participante2,
            ResultadoFinal
        }

        public class Answer
        {
            public string Text { get; set; } = "";
            public int Points { get; set; } = 0;
            public bool Revealed { get; set; } = false;
        }

        public class Question
        {
            public string Text { get; set; } = "";
            public List<Answer> Answers { get; set; } = new List<Answer>();
        }

        public class FastMoneyAnswer
        {
            public string QuestionText { get; set; } = "";
            public string AnswerTextP1 { get; set; } = "";
            public int PointsP1 { get; set; } = 0;
            public string AnswerTextP2 { get; set; } = "";
            public int PointsP2 { get; set; } = 0;
        }

        // --- ESTADO GLOBAL DEL JUEGO ---
        static ModoJuego estadoActual = ModoJuego.ConfiguracionNombres;
        static List<Question> normalQuestions = new List<Question>();
        static List<Question> fastMoneyQuestions = new List<Question>();

        // --- NOMBRES DE LOS EQUIPOS ---
        static string team1Name = "EQUIPO 1";
        static string team2Name = "EQUIPO 2";
        static bool editandoEquipo1 = true;
        static float cursorBlinkTimer = 0.0f;

        static int currentQIdx = 0;
        static int scoreTeam1 = 0;
        static int scoreTeam2 = 0;
        static int roundPoints = 0;
        static int currentTurnTeam = 1;
        static int strikes = 0;

        // --- VARIABLES DE SECCIÓN RÁPIDA ---
        static List<Question> activeFastQuestions = new List<Question>();
        static FastMoneyAnswer[] fastAnswers = new FastMoneyAnswer[5];
        static int currentFastQIdx = 0;
        static int totalFastMoneyPoints = 0;
        static int winningTeam = 0;

        static float timerFastMoney = 25.0f;
        static bool timerActive = false;

        // --- RECURSOS (AUDIO, FUENTE Y TEXTURA) ---
        static Sound sndCorrect;
        static Sound sndError;
        static Sound sndWin;

        static Font customFont;
        static Texture2D bgTexture;

        // --- BÚSQUEDA INTELIGENTE DE ARCHIVOS ---
        static string ResolverRutaArchivo(string nombreArchivo)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string currentDir = Directory.GetCurrentDirectory();

            string[] rutasPosibles = new string[]
            {
                Path.Combine(baseDir, nombreArchivo),
                Path.Combine(currentDir, nombreArchivo),
                Path.Combine(baseDir, "..", "..", "..", nombreArchivo), // Raíz del proyecto (.csproj)
                Path.Combine(currentDir, "..", nombreArchivo)
            };

            foreach (var r in rutasPosibles)
            {
                string rutaFull = Path.GetFullPath(r);
                if (File.Exists(rutaFull))
                {
                    return rutaFull;
                }
            }
            return null;
        }

        // --- CARGADORES AUXILIARES CON DIAGNÓSTICO EN CONSOLA ---
        static Sound CargarSonidoConDiagnostico(string nombreArchivo)
        {
            string ruta = ResolverRutaArchivo(nombreArchivo);
            if (ruta != null)
            {
                Sound snd = Raylib.LoadSound(ruta);
                if (Raylib.IsSoundValid(snd))
                {
                    Console.WriteLine($"[AUDIO OK] {nombreArchivo} -> {ruta}");
                    return snd;
                }
            }
            Console.WriteLine($"[AUDIO AVISO] No se encontró {nombreArchivo} (Recuerda usar .wav o .mp3)");
            return default;
        }

        static Font CargarFuenteConDiagnostico(string nombreArchivo)
        {
            string ruta = ResolverRutaArchivo(nombreArchivo);
            if (ruta != null)
            {
                List<int> codepoints = new List<int>();
                for (int i = 32; i <= 255; i++)
                {
                    codepoints.Add(i);
                }
                int[] codepointsArray = codepoints.ToArray();

                Font font = Raylib.LoadFontEx(ruta, 96, codepointsArray, codepointsArray.Length);

                if (Raylib.IsFontValid(font))
                {
                    Raylib.SetTextureFilter(font.Texture, TextureFilter.Bilinear);
                    Console.WriteLine($"[FUENTE OK] {nombreArchivo} cargada con acentos -> {ruta}");
                    return font;
                }
            }
            Console.WriteLine($"[FUENTE AVISO] No se encontró {nombreArchivo}. Se usará la fuente por defecto.");
            return default;
        }

        static Texture2D CargarTexturaConDiagnostico(string nombreArchivo)
        {
            string ruta = ResolverRutaArchivo(nombreArchivo);
            if (ruta != null)
            {
                Texture2D tex = Raylib.LoadTexture(ruta);
                if (Raylib.IsTextureValid(tex))
                {
                    Raylib.SetTextureFilter(tex, TextureFilter.Bilinear);
                    Console.WriteLine($"[TEXTURA OK] {nombreArchivo} -> {ruta}");
                    return tex;
                }
            }
            Console.WriteLine($"[TEXTURA AVISO] No se encontró {nombreArchivo}. Se usará el fondo de color sólido.");
            return default;
        }

        // --- IMPRESIÓN DE GUÍA DE PREGUNTAS Y RESPUESTAS EN CMD ---
        static void ImprimirPreguntaNormalEnConsola()
        {
            if (normalQuestions.Count > 0 && currentQIdx < normalQuestions.Count)
            {
                var q = normalQuestions[currentQIdx];
                Console.WriteLine("==================================================");
                Console.WriteLine($"[CMD GUÍA CONDUCTOR] MODO NORMAL - PREGUNTA {currentQIdx + 1}/{normalQuestions.Count}");
                Console.WriteLine($"PREGUNTA: {q.Text}");
                Console.WriteLine("--------------------------------------------------");
                Console.WriteLine("RESPUESTAS Y PUNTAJES (Usa las teclas 1-5 para revelar):");
                for (int i = 0; i < q.Answers.Count; i++)
                {
                    var ans = q.Answers[i];
                    string est = ans.Revealed ? "[REVELADA]" : "[OCULTA]";
                    Console.WriteLine($"  Tecla [{i + 1}]: {ans.Text} ({ans.Points} pts) {est}");
                }
                Console.WriteLine("==================================================");
            }
        }

        static void ImprimirGuiaSeccionRapidaCompleta()
        {
            Console.WriteLine("==================================================");
            Console.WriteLine("[CMD GUÍA CONDUCTOR] SECCIÓN RÁPIDA - GUÍA DE PREGUNTAS");
            Console.WriteLine("==================================================");
            for (int i = 0; i < activeFastQuestions.Count; i++)
            {
                var q = activeFastQuestions[i];
                Console.WriteLine($"PREGUNTA {i + 1}: {q.Text}");
                Console.WriteLine("  OPCIONES Y PUNTAJES:");
                for (int j = 0; j < q.Answers.Count; j++)
                {
                    var ans = q.Answers[j];
                    Console.WriteLine($"    Tecla [{j + 1}]: {ans.Text} ({ans.Points} pts)");
                }
            }
            Console.WriteLine("==================================================");
        }

        static void ImprimirPreguntaRapidaActualEnConsola()
        {
            if (currentFastQIdx < activeFastQuestions.Count)
            {
                var q = activeFastQuestions[currentFastQIdx];
                string partic = (estadoActual == ModoJuego.SeccionRapida_Participante1) ? "PARTICIPANTE 1" : "PARTICIPANTE 2";
                Console.WriteLine($"--------------------------------------------------");
                Console.WriteLine($"[CMD GUÍA RÁPIDA] {partic} - PREGUNTA {currentFastQIdx + 1} DE 5");
                Console.WriteLine($"PREGUNTA: {q.Text}");
                Console.WriteLine("OPCIONES TECLADO:");
                for (int j = 0; j < q.Answers.Count; j++)
                {
                    var ans = q.Answers[j];
                    Console.WriteLine($"  Tecla [{j + 1}]: {ans.Text} ({ans.Points} pts)");
                Console.WriteLine("  Tecla [0] o [X]: INCORRECTO / PASO (0 pts)");
                }
                Console.WriteLine("--------------------------------------------------");
            }
        }

        // --- PUNTO DE ENTRADA PRINCIPAL ---
        static void Main(string[] args)
        {
            const int screenWidth = 1280;
            const int screenHeight = 720;

            Raylib.SetConfigFlags(ConfigFlags.ResizableWindow);
            Raylib.InitWindow(screenWidth, screenHeight, "100 RENOS CONTARON");
            Raylib.SetTargetFPS(60);

            // Inicializar motor de sonido
            Raylib.InitAudioDevice();

            // Cargar Efectos de Sonido
            sndCorrect = CargarSonidoConDiagnostico("correct_ding.wav");
            if (!Raylib.IsSoundValid(sndCorrect)) sndCorrect = CargarSonidoConDiagnostico("correct_ding.mp3");

            sndError = CargarSonidoConDiagnostico("error_buzzer.wav");
            if (!Raylib.IsSoundValid(sndError)) sndError = CargarSonidoConDiagnostico("error_buzzer.mp3");

            sndWin = CargarSonidoConDiagnostico("win_fanfare.wav");
            if (!Raylib.IsSoundValid(sndWin)) sndWin = CargarSonidoConDiagnostico("win_fanfare.mp3");

            // Cargar Fuente TTF Personalizada
            customFont = CargarFuenteConDiagnostico("arial.TTF");

            // Cargar Fondo
            bgTexture = CargarTexturaConDiagnostico("patron_fondo_polished.png");

            // Cargar Preguntas desde Archivos CSV
            string csvNormalRuta = ResolverRutaArchivo("100_mexicanos_dijeron_cultura_mexicana-v2.csv") ?? "100_mexicanos_dijeron_cultura_mexicana-v2.csv";
            LoadNormalQuestions(csvNormalRuta);

            string csvRapidaRuta = ResolverRutaArchivo("100_mexicanos_seccion_rapida.csv") ?? "100_mexicanos_seccion_rapida.csv";
            LoadFastMoneyQuestions(csvRapidaRuta);

            // Bucle Principal del Juego
            while (!Raylib.WindowShouldClose())
            {
                float deltaTime = Raylib.GetFrameTime();
                cursorBlinkTimer += deltaTime;
                ActualizarTemporizador(deltaTime);

                HandleInput();

                Raylib.BeginDrawing();
                Raylib.ClearBackground(new Color(10, 25, 60, 255));

                if (estadoActual == ModoJuego.ConfiguracionNombres)
                {
                    DrawSetupUI();
                }
                else if (estadoActual == ModoJuego.Normal)
                {
                    DrawUI();
                }
                else
                {
                    DrawFastMoneyUI();
                }

                Raylib.EndDrawing();
            }

            // Descargar Recursos
            if (Raylib.IsSoundValid(sndCorrect)) Raylib.UnloadSound(sndCorrect);
            if (Raylib.IsSoundValid(sndError)) Raylib.UnloadSound(sndError);
            if (Raylib.IsSoundValid(sndWin)) Raylib.UnloadSound(sndWin);
            if (Raylib.IsFontValid(customFont)) Raylib.UnloadFont(customFont);
            if (Raylib.IsTextureValid(bgTexture)) Raylib.UnloadTexture(bgTexture);

            Raylib.CloseAudioDevice();
            Raylib.CloseWindow();
        }

        // --- REPRODUCCIÓN DE SONIDO ---
        static void ReproducirSonido(Sound snd, int freqBeepFallback = 800)
        {
            if (Raylib.IsSoundValid(snd))
            {
                Raylib.PlaySound(snd);
            }
            else
            {
                try { Console.Beep(freqBeepFallback, 150); } catch { }
            }
        }

        // --- LÓGICA DE TRANSICIÓN Y SECCIÓN RÁPIDA ---
        static void AsignarPuntosYVerificarGanador()
        {
            if (currentTurnTeam == 1) scoreTeam1 += roundPoints;
            else scoreTeam2 += roundPoints;
            roundPoints = 0;

            ReproducirSonido(sndWin, 1000);

            // Verificar meta de 200 puntos
            if (scoreTeam1 >= 200 || scoreTeam2 >= 200)
            {
                winningTeam = (scoreTeam1 >= 200) ? 1 : 2;
                IniciarSeccionRapida();
            }
        }

        static void IniciarSeccionRapida()
        {
            estadoActual = ModoJuego.SeccionRapida_Participante1;
            currentFastQIdx = 0;
            totalFastMoneyPoints = 0;

            Random rng = new Random();
            activeFastQuestions.Clear();
            List<Question> pool = new List<Question>(fastMoneyQuestions);

            for (int i = 0; i < 5 && pool.Count > 0; i++)
            {
                int idx = rng.Next(pool.Count);
                activeFastQuestions.Add(pool[idx]);
                pool.RemoveAt(idx);

                fastAnswers[i] = new FastMoneyAnswer
                {
                    QuestionText = activeFastQuestions[i].Text
                };
            }

            timerFastMoney = 25.0f; // 25 segundos para Participante 1
            timerActive = true;

            ImprimirGuiaSeccionRapidaCompleta();
            ImprimirPreguntaRapidaActualEnConsola();
        }

        static void AvanzarParticipante2()
        {
            estadoActual = ModoJuego.SeccionRapida_Participante2;
            currentFastQIdx = 0;
            timerFastMoney = 30.0f; // 30 segundos para Participante 2
            timerActive = true;

            Console.WriteLine("==================================================");
            Console.WriteLine($"[CMD] ¡TURNO DEL PARTICIPANTE 2! (30 Segundos)");
            Console.WriteLine("==================================================");
            ImprimirPreguntaRapidaActualEnConsola();
        }

        static void RegistrarRespuestaRapida(int answerIndex)
        {
            if (currentFastQIdx >= 5) return;

            var q = activeFastQuestions[currentFastQIdx];
            if (answerIndex >= 0 && answerIndex < q.Answers.Count)
            {
                var ans = q.Answers[answerIndex];

                if (estadoActual == ModoJuego.SeccionRapida_Participante1)
                {
                    fastAnswers[currentFastQIdx].AnswerTextP1 = ans.Text;
                    fastAnswers[currentFastQIdx].PointsP1 = ans.Points;
                    totalFastMoneyPoints += ans.Points;
                    ReproducirSonido(sndCorrect, 900);
                }
                else if (estadoActual == ModoJuego.SeccionRapida_Participante2)
                {
                    // Validar duplicado con Participante 1
                    if (ans.Text.Equals(fastAnswers[currentFastQIdx].AnswerTextP1, StringComparison.OrdinalIgnoreCase))
                    {
                        Console.WriteLine($"[CMD AVISO] ¡Respuesta '{ans.Text}' duplicada con Participante 1! Elige otra u opción [0]/[X] para 0 pts.");
                        ReproducirSonido(sndError, 300); // Respuesta duplicada
                        return;
                    }

                    fastAnswers[currentFastQIdx].AnswerTextP2 = ans.Text;
                    fastAnswers[currentFastQIdx].PointsP2 = ans.Points;
                    totalFastMoneyPoints += ans.Points;
                    ReproducirSonido(sndCorrect, 900);
                }
            }
            else
            {
                // Registrar respuesta Incorrecta / Error / Paso (0 pts)
                if (estadoActual == ModoJuego.SeccionRapida_Participante1)
                {
                    fastAnswers[currentFastQIdx].AnswerTextP1 = "X (INCORRECTO)";
                    fastAnswers[currentFastQIdx].PointsP1 = 0;
                    Console.WriteLine($"[CMD RÁPIDA] P1 - Pregunta {currentFastQIdx + 1}: Marcada como INCORRECTA / PASO (0 pts)");
                    ReproducirSonido(sndError, 300);
                }
                else if (estadoActual == ModoJuego.SeccionRapida_Participante2)
                {
                    fastAnswers[currentFastQIdx].AnswerTextP2 = "X (INCORRECTO)";
                    fastAnswers[currentFastQIdx].PointsP2 = 0;
                    Console.WriteLine($"[CMD RÁPIDA] P2 - Pregunta {currentFastQIdx + 1}: Marcada como INCORRECTA / PASO (0 pts)");
                    ReproducirSonido(sndError, 300);
                }
            }

            currentFastQIdx++;
            if (currentFastQIdx >= 5)
            {
                if (estadoActual == ModoJuego.SeccionRapida_Participante1)
                {
                    AvanzarParticipante2();
                }
                else
                {
                    estadoActual = ModoJuego.ResultadoFinal;
                    timerActive = false;
                    Console.WriteLine("==================================================");
                    Console.WriteLine($"[CMD RESULTADO FINAL] Puntos Totales: {totalFastMoneyPoints} / 100");
                    if (totalFastMoneyPoints >= 100)
                    {
                        Console.WriteLine("¡FELICIDADES! ¡SE ALCANZÓ LA META DE 100 PUNTOS!");
                        ReproducirSonido(sndWin, 1000);
                    }
                    else
                    {
                        Console.WriteLine("No se alcanzó la meta de 100 puntos.");
                    }
                    Console.WriteLine("==================================================");
                }
            }
            else
            {
                ImprimirPreguntaRapidaActualEnConsola();
            }
        }

        static void ActualizarTemporizador(float dt)
        {
            if (timerActive && timerFastMoney > 0)
            {
                timerFastMoney -= dt;
                if (timerFastMoney <= 0)
                {
                    timerFastMoney = 0;
                    ReproducirSonido(sndError, 300);
                    Console.WriteLine("[CMD ALERTA] ¡TIEMPO AGOTADO!");
                }
            }
        }

        // --- MANEJO DE TECLADO ---
        static void HandleInput()
        {
            if (estadoActual == ModoJuego.ConfiguracionNombres)
            {
                // Captura de texto tipeado
                int key = Raylib.GetCharPressed();
                while (key > 0)
                {
                    if ((key >= 32) && (key <= 125))
                    {
                        if (editandoEquipo1 && team1Name.Length < 16)
                        {
                            if (team1Name == "EQUIPO 1") team1Name = "";
                            team1Name += (char)key;
                        }
                        else if (!editandoEquipo1 && team2Name.Length < 16)
                        {
                            if (team2Name == "EQUIPO 2") team2Name = "";
                            team2Name += (char)key;
                        }
                    }
                    key = Raylib.GetCharPressed();
                }

                // Borrar carácter
                if (Raylib.IsKeyPressed(KeyboardKey.Backspace))
                {
                    if (editandoEquipo1 && team1Name.Length > 0)
                    {
                        team1Name = team1Name.Substring(0, team1Name.Length - 1);
                    }
                    else if (!editandoEquipo1 && team2Name.Length > 0)
                    {
                        team2Name = team2Name.Substring(0, team2Name.Length - 1);
                    }
                }

                // Alternar con TAB
                if (Raylib.IsKeyPressed(KeyboardKey.Tab))
                {
                    editandoEquipo1 = !editandoEquipo1;
                }

                // Confirmar con ENTER
                if (Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.KpEnter))
                {
                    if (editandoEquipo1)
                    {
                        if (string.IsNullOrWhiteSpace(team1Name)) team1Name = "EQUIPO 1";
                        editandoEquipo1 = false;
                    }
                    else
                    {
                        if (string.IsNullOrWhiteSpace(team2Name)) team2Name = "EQUIPO 2";
                        estadoActual = ModoJuego.Normal;
                        ImprimirPreguntaNormalEnConsola();
                    }
                }
            }
            else if (estadoActual == ModoJuego.Normal)
            {
                // Teclas [1-5]: Revelar Respuesta Normal
                for (int i = 0; i < 5; i++)
                {
                    if (Raylib.IsKeyPressed(KeyboardKey.One + i))
                    {
                        RevealAnswer(i);
                    }
                }

                // Tecla [X]: Strike
                if (Raylib.IsKeyPressed(KeyboardKey.X))
                {
                    strikes = (strikes + 1) % 4;
                    Console.WriteLine($"[CMD] Strike registrado ({strikes}/3)");
                    if (strikes > 0)
                    {
                        ReproducirSonido(sndError, 300);
                    }
                }

                // Tecla [T]: Cambiar Equipo Activo
                if (Raylib.IsKeyPressed(KeyboardKey.T))
                {
                    currentTurnTeam = (currentTurnTeam == 1) ? 2 : 1;
                    string teamName = (currentTurnTeam == 1) ? team1Name : team2Name;
                    Console.WriteLine($"[CMD] Cambió el turno a: {teamName}");
                }

                // Tecla [A]: Asignar Puntos al Equipo Activo y evaluar victoria (200 pts)
                if (Raylib.IsKeyPressed(KeyboardKey.A))
                {
                    string teamName = (currentTurnTeam == 1) ? team1Name : team2Name;
                    Console.WriteLine($"[CMD] ¡{roundPoints} puntos asignados a {teamName}!");
                    AsignarPuntosYVerificarGanador();
                }

                // Tecla [N]: Siguiente Pregunta
                if (Raylib.IsKeyPressed(KeyboardKey.N))
                {
                    NextQuestion();
                }

                // Tecla [R]: Rebarajar Preguntas
                if (Raylib.IsKeyPressed(KeyboardKey.R))
                {
                    ShuffleQuestions();
                    currentQIdx = 0;
                    strikes = 0;
                    roundPoints = 0;
                    Console.WriteLine("[CMD] Preguntas rebarajadas.");
                    ImprimirPreguntaNormalEnConsola();
                }
            }
            else if (estadoActual == ModoJuego.SeccionRapida_Participante1 || estadoActual == ModoJuego.SeccionRapida_Participante2)
            {
                // Teclas [1-8]: Registrar respuesta válida dada por el participante
                for (int i = 0; i < 8; i++)
                {
                    if (Raylib.IsKeyPressed(KeyboardKey.One + i) || Raylib.IsKeyPressed(KeyboardKey.Kp1 + i))
                    {
                        RegistrarRespuestaRapida(i);
                    }
                }

                // Teclas [0] o [X]: Registrar ERROR / INCORRECTO / PASO (0 puntos)
                if (Raylib.IsKeyPressed(KeyboardKey.Zero) || Raylib.IsKeyPressed(KeyboardKey.Kp0) || Raylib.IsKeyPressed(KeyboardKey.X))
                {
                    RegistrarRespuestaRapida(-1);
                }
            }
            else if (estadoActual == ModoJuego.ResultadoFinal)
            {
                // Tecla [R]: Reiniciar el juego completo
                if (Raylib.IsKeyPressed(KeyboardKey.R))
                {
                    estadoActual = ModoJuego.ConfiguracionNombres;
                    team1Name = "EQUIPO 1";
                    team2Name = "EQUIPO 2";
                    editandoEquipo1 = true;
                    scoreTeam1 = 0;
                    scoreTeam2 = 0;
                    roundPoints = 0;
                    strikes = 0;
                    currentQIdx = 0;
                    ShuffleQuestions();
                    Console.WriteLine("[CMD] Juego reiniciado a la pantalla de configuración.");
                }
            }
        }

        static void RevealAnswer(int index)
        {
            if (currentQIdx < normalQuestions.Count && index < normalQuestions[currentQIdx].Answers.Count)
            {
                var ans = normalQuestions[currentQIdx].Answers[index];
                if (!ans.Revealed)
                {
                    ans.Revealed = true;
                    roundPoints += ans.Points;
                    Console.WriteLine($"[CMD REVELADA] [{index + 1}] {ans.Text} -> {ans.Points} pts | Puntos en Bote: {roundPoints}");
                    ReproducirSonido(sndCorrect, 900);
                }
            }
        }

        static void NextQuestion()
        {
            if (normalQuestions.Count > 0)
            {
                currentQIdx++;
                if (currentQIdx >= normalQuestions.Count)
                {
                    currentQIdx = 0;
                    ShuffleQuestions();
                }
                strikes = 0;
                roundPoints = 0;
                ImprimirPreguntaNormalEnConsola();
            }
        }

        static void ShuffleQuestions()
        {
            Random rng = new Random();
            int n = normalQuestions.Count;
            while (n > 1)
            {
                n--;
                int k = rng.Next(n + 1);
                var value = normalQuestions[k];
                normalQuestions[k] = normalQuestions[n];
                normalQuestions[n] = value;
            }
            foreach (var q in normalQuestions)
            {
                foreach (var a in q.Answers)
                {
                    a.Revealed = false;
                }
            }
        }

        // --- CARGA DE PREGUNTAS DESDE CSV ---
        static void LoadNormalQuestions(string filename)
        {
            normalQuestions.Clear();
            if (!File.Exists(filename)) return;

            var lines = File.ReadAllLines(filename);
            if (lines.Length <= 1) return;

            for (int l = 1; l < lines.Length; l++)
            {
                string line = lines[l].Trim();
                if (string.IsNullOrEmpty(line)) continue;

                var row = ParseCSVLine(line);
                if (row.Count < 3) continue;

                Question q = new Question();
                q.Text = row[0];

                for (int i = 1; i + 1 < row.Count && i <= 9; i += 2)
                {
                    if (!string.IsNullOrEmpty(row[i]) && row[i] != "Pregunta")
                    {
                        int pts = 0;
                        int.TryParse(row[i + 1], out pts);
                        q.Answers.Add(new Answer { Text = row[i], Points = pts, Revealed = false });
                    }
                }
                if (q.Answers.Count > 0) normalQuestions.Add(q);
            }

            ShuffleQuestions();
        }

        static void LoadFastMoneyQuestions(string filename)
        {
            fastMoneyQuestions.Clear();
            if (!File.Exists(filename)) return;

            var lines = File.ReadAllLines(filename);
            if (lines.Length <= 1) return;

            for (int l = 1; l < lines.Length; l++)
            {
                string line = lines[l].Trim();
                if (string.IsNullOrEmpty(line)) continue;

                var row = ParseCSVLine(line);
                if (row.Count < 3) continue;

                Question q = new Question();
                q.Text = row[0];

                for (int i = 1; i + 1 < row.Count && i <= 15; i += 2)
                {
                    if (!string.IsNullOrEmpty(row[i]) && row[i] != "Pregunta")
                    {
                        int pts = 0;
                        int.TryParse(row[i + 1], out pts);
                        q.Answers.Add(new Answer { Text = row[i], Points = pts, Revealed = false });
                    }
                }
                if (q.Answers.Count > 0) fastMoneyQuestions.Add(q);
            }
        }

        static List<string> ParseCSVLine(string line)
        {
            List<string> result = new List<string>();
            string cell = "";
            bool inQuotes = false;
            foreach (char c in line)
            {
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (c == ',' && !inQuotes)
                {
                    result.Add(cell);
                    cell = "";
                }
                else
                {
                    cell += c;
                }
            }
            result.Add(cell);
            return result;
        }

        // --- MÉTODOS AUXILIARES DE FUENTE PERSONALIZADA ---
        static void DibujarTexto(string texto, float x, float y, float fontSize, Color color, float spacing = 1.0f)
        {
            if (Raylib.IsFontValid(customFont))
            {
                Raylib.DrawTextEx(customFont, texto, new Vector2(x, y), fontSize, spacing, color);
            }
            else
            {
                Raylib.DrawText(texto, (int)x, (int)y, (int)fontSize, color);
            }
        }

        static float MedirAnchoTexto(string texto, float fontSize, float spacing = 1.0f)
        {
            if (Raylib.IsFontValid(customFont))
            {
                return Raylib.MeasureTextEx(customFont, texto, fontSize, spacing).X;
            }
            return Raylib.MeasureText(texto, (int)fontSize);
        }

        // --- DIBUJA UN MARCO CON ESTILO DORADO Y DEGRADADO CÁLIDO METÁLICO 3D ---
        static void DibujarMarcoDoradoGradient(Rectangle rect, float roundness, int segments, Color colorTopHeader = default)
        {
            // 1. Sombra proyectada (Drop Shadow)
            Rectangle shadowRect = new Rectangle(rect.X + 4, rect.Y + 4, rect.Width, rect.Height);
            Raylib.DrawRectangleRounded(shadowRect, roundness, segments, new Color(0, 0, 0, 90));

            // 2. Borde Dorado Exterior (Metálico)
            Raylib.DrawRectangleRounded(rect, roundness, segments, new Color(255, 215, 0, 255));

            // 3. Degradado de Fondo Interior
            Rectangle innerRect = new Rectangle(rect.X + 3, rect.Y + 3, rect.Width - 6, rect.Height - 6);

            Raylib.DrawRectangleGradientV((int)innerRect.X, (int)innerRect.Y, (int)innerRect.Width, (int)innerRect.Height,
                                          new Color(110, 68, 32, 245),
                                          new Color(58, 34, 14, 250));

            // 4. Barra de acento opcional
            if (colorTopHeader.A > 0)
            {
                Rectangle headerAccent = new Rectangle(innerRect.X + 2, innerRect.Y + 2, innerRect.Width - 4, innerRect.Height * 0.25f);
                Raylib.DrawRectangleRounded(headerAccent, roundness, segments, colorTopHeader);
            }

            // 5. Contorno Dorado Final
            Raylib.DrawRectangleRoundedLinesEx(rect, roundness, segments, 2.0f, new Color(255, 235, 150, 255));
        }

        // --- DIBUJO DE PANTALLA INICIAL DE CONFIGURACIÓN DE EQUIPOS ---
        static void DrawSetupUI()
        {
            int W = Raylib.GetScreenWidth();
            int H = Raylib.GetScreenHeight();

            // Fondo
            if (Raylib.IsTextureValid(bgTexture))
            {
                Rectangle src = new Rectangle(0, 0, bgTexture.Width, bgTexture.Height);
                Rectangle dest = new Rectangle(0, 0, W, H);
                Raylib.DrawTexturePro(bgTexture, src, dest, Vector2.Zero, 0.0f, Color.White);
            }

            // Título Principal
            float titleSize = H / 14f;
            string title = "100 RENOS CONTARON";
            float titleW = MedirAnchoTexto(title, titleSize);
            DibujarTexto(title, (W - titleW) / 2f + 3, H * 0.08f + 3, titleSize, new Color(40, 20, 0, 200));
            DibujarTexto(title, (W - titleW) / 2f, H * 0.08f, titleSize, new Color(255, 220, 80, 255));

            // Subtítulo
            string sub = "REGISTRO DE EQUIPOS";
            float subW = MedirAnchoTexto(sub, 28f);
            DibujarTexto(sub, (W - subW) / 2f, H * 0.20f, 28f, Color.Gold);

            // Cuadro Equipo 1
            Rectangle box1 = new Rectangle(W * 0.2f, H * 0.32f, W * 0.6f, H * 0.14f);
            Color header1Color = editandoEquipo1 ? new Color(220, 40, 40, 255) : new Color(120, 30, 30, 180);
            DibujarMarcoDoradoGradient(box1, 0.2f, 12, header1Color);

            if (editandoEquipo1)
            {
                Raylib.DrawRectangleRoundedLinesEx(box1, 0.2f, 12, 4.0f, Color.Yellow);
            }

            DibujarTexto("EQUIPO 1 (ROJO):", box1.X + 25f, box1.Y + 12f, 20f, Color.White);

            string cursor1 = (editandoEquipo1 && (int)(cursorBlinkTimer * 2) % 2 == 0) ? "_" : "";
            DibujarTexto($"{team1Name}{cursor1}", box1.X + 25f, box1.Y + 45f, 28f, Color.Yellow);

            // Cuadro Equipo 2
            Rectangle box2 = new Rectangle(W * 0.2f, H * 0.52f, W * 0.6f, H * 0.14f);
            Color header2Color = !editandoEquipo1 ? new Color(40, 140, 220, 255) : new Color(30, 80, 130, 180);
            DibujarMarcoDoradoGradient(box2, 0.2f, 12, header2Color);

            if (!editandoEquipo1)
            {
                Raylib.DrawRectangleRoundedLinesEx(box2, 0.2f, 12, 4.0f, Color.Yellow);
            }

            DibujarTexto("EQUIPO 2 (AZUL):", box2.X + 25f, box2.Y + 12f, 20f, Color.White);

            string cursor2 = (!editandoEquipo1 && (int)(cursorBlinkTimer * 2) % 2 == 0) ? "_" : "";
            DibujarTexto($"{team2Name}{cursor2}", box2.X + 25f, box2.Y + 45f, 28f, Color.SkyBlue);

            // Instrucciones de control
            string help1 = "Escribe el nombre del equipo y presiona [ENTER] o [TAB] para alternar.";
            float help1W = MedirAnchoTexto(help1, 20f);
            DibujarTexto(help1, (W - help1W) / 2f, H * 0.74f, 20f, Color.White);

            string help2 = "Presiona [ENTER] para confirmar e INICIAR EL JUEGO";
            float help2W = MedirAnchoTexto(help2, 22f);
            DibujarTexto(help2, (W - help2W) / 2f, H * 0.82f, 22f, Color.Lime);
        }

        // --- DIBUJO DE LA INTERFAZ MODO NORMAL ---
        static void DrawUI()
        {
            int W = Raylib.GetScreenWidth();
            int H = Raylib.GetScreenHeight();

            float roundness = 0.22f;
            int segments = 12;

            // 0. Fondo Escalado
            if (Raylib.IsTextureValid(bgTexture))
            {
                Rectangle src = new Rectangle(0, 0, bgTexture.Width, bgTexture.Height);
                Rectangle dest = new Rectangle(0, 0, W, H);
                Raylib.DrawTexturePro(bgTexture, src, dest, Vector2.Zero, 0.0f, Color.White);
            }

            // 1. Título Principal
            float titleSize = H / 18f;
            string title = "100 RENOS CONTARON";
            float titleW = MedirAnchoTexto(title, titleSize);
            float titleX = (W - titleW) / 2f;
            float titleY = H * 0.02f;

            DibujarTexto(title, titleX + 3, titleY + 3, titleSize, new Color(40, 20, 0, 200));
            DibujarTexto(title, titleX, titleY, titleSize, new Color(255, 220, 80, 255));

            // 2. Marcadores de Equipos con Nombres Personalizados
            float cardFontSize = H / 26f;

            // Equipo 1 (Rojo)
            Rectangle t1Box = new Rectangle(W * 0.04f, H * 0.09f, W * 0.28f, H * 0.09f);
            DibujarMarcoDoradoGradient(t1Box, roundness, segments, new Color(180, 30, 30, 180));
            string t1Text = $"{team1Name}: {scoreTeam1} pts";
            float t1W = MedirAnchoTexto(t1Text, cardFontSize);
            DibujarTexto(t1Text, t1Box.X + (t1Box.Width - t1W) / 2f, t1Box.Y + (t1Box.Height - cardFontSize) / 2f, cardFontSize, Color.White);

            // Bote en Juego (Dorado)
            Rectangle roundBox = new Rectangle(W * 0.37f, H * 0.26f, W * 0.26f, H * 0.09f);
            roundBox.Y = H * 0.09f;
            DibujarMarcoDoradoGradient(roundBox, roundness, segments, new Color(220, 160, 0, 200));
            string roundText = $"EN JUEGO: {roundPoints} pts";
            float roundW = MedirAnchoTexto(roundText, cardFontSize);
            DibujarTexto(roundText, roundBox.X + (roundBox.Width - roundW) / 2f, roundBox.Y + (roundBox.Height - cardFontSize) / 2f, cardFontSize, Color.Gold);

            // Equipo 2 (Azul)
            Rectangle t2Box = new Rectangle(W * 0.68f, H * 0.09f, W * 0.28f, H * 0.09f);
            DibujarMarcoDoradoGradient(t2Box, roundness, segments, new Color(30, 120, 180, 180));
            string t2Text = $"{team2Name}: {scoreTeam2} pts";
            float t2W = MedirAnchoTexto(t2Text, cardFontSize);
            DibujarTexto(t2Text, t2Box.X + (t2Box.Width - t2W) / 2f, t2Box.Y + (t2Box.Height - cardFontSize) / 2f, cardFontSize, Color.White);

            if (normalQuestions.Count > 0 && currentQIdx < normalQuestions.Count)
            {
                var q = normalQuestions[currentQIdx];

                // 3. Cuadro de Pregunta Dorado
                Rectangle qBox = new Rectangle(W * 0.04f, H * 0.20f, W * 0.92f, H * 0.08f);
                DibujarMarcoDoradoGradient(qBox, 0.20f, segments);

                string qText = q.Text;
                float qTextW = MedirAnchoTexto(qText, cardFontSize);
                if (qTextW > qBox.Width - 30) cardFontSize = H / 32f;
                DibujarTexto(qText, qBox.X + 20, qBox.Y + (qBox.Height - cardFontSize) / 2f, cardFontSize, Color.White);

                // 4. Tarjetas de Respuestas Doradas
                float cardH = H * 0.09f;
                float startY = H * 0.30f;
                float gap = H * 0.015f;
                float ansFontSize = H / 26f;

                for (int i = 0; i < 5; i++)
                {
                    float topY = startY + i * (cardH + gap);
                    Rectangle cardRect = new Rectangle(W * 0.08f, topY, W * 0.84f, cardH);

                    DibujarMarcoDoradoGradient(cardRect, 0.25f, segments);

                    if (i < q.Answers.Count)
                    {
                        var ans = q.Answers[i];
                        if (ans.Revealed)
                        {
                            string ansStr = $"{i + 1}. {ans.Text}";
                            DibujarTexto(ansStr, cardRect.X + 25, cardRect.Y + (cardRect.Height - ansFontSize) / 2f, ansFontSize, Color.White);

                            string ptsStr = $"{ans.Points} pts";
                            float ptsW = MedirAnchoTexto(ptsStr, ansFontSize);
                            DibujarTexto(ptsStr, cardRect.X + cardRect.Width - ptsW - 25, cardRect.Y + (cardRect.Height - ansFontSize) / 2f, ansFontSize, Color.Gold);
                        }
                        else
                        {
                            string hiddenStr = $"[{i + 1}]   ?  ?  ?";
                            float hiddenW = MedirAnchoTexto(hiddenStr, ansFontSize);
                            DibujarTexto(hiddenStr, cardRect.X + (cardRect.Width - hiddenW) / 2f, cardRect.Y + (cardRect.Height - ansFontSize) / 2f, ansFontSize, new Color(230, 205, 150, 255));
                        }
                    }
                    else
                    {
                        string dashStr = "- - -";
                        float dashW = MedirAnchoTexto(dashStr, ansFontSize);
                        DibujarTexto(dashStr, cardRect.X + (cardRect.Width - dashW) / 2f, cardRect.Y + (cardRect.Height - dashW) / 2f, ansFontSize, new Color(140, 110, 75, 255));
                    }
                }

                // 5. Sección de STRIKES
                Rectangle strikeBox = new Rectangle(W * 0.08f, H * 0.83f, W * 0.42f, H * 0.08f);
                DibujarMarcoDoradoGradient(strikeBox, 0.25f, segments);

                float strikeFontSize = H / 22f;
                DibujarTexto("STRIKES:", strikeBox.X + 20, strikeBox.Y + (strikeBox.Height - strikeFontSize) / 2f, strikeFontSize, Color.Gold);

                for (int s = 0; s < 3; s++)
                {
                    string strikeChar = (s < strikes) ? "X" : "-";
                    Color strikeColor = (s < strikes) ? new Color(245, 45, 45, 255) : new Color(140, 110, 75, 200);
                    float posX = strikeBox.X + (strikeBox.Width * 0.52f) + s * (W * 0.045f);
                    float posY = strikeBox.Y + (strikeBox.Height - strikeFontSize) / 2f;

                    if (s < strikes)
                    {
                        DibujarTexto("X", posX + 2, posY + 2, strikeFontSize, new Color(80, 0, 0, 220));
                    }
                    DibujarTexto(strikeChar, posX, posY, strikeFontSize, strikeColor);
                }

                // 6. Turno de Equipo con Nombre Personalizado
                Rectangle turnBox = new Rectangle(W * 0.54f, H * 0.83f, W * 0.38f, H * 0.08f);
                DibujarMarcoDoradoGradient(turnBox, 0.25f, segments);

                float turnFontSize = H / 28f;
                string activeTeamName = (currentTurnTeam == 1) ? team1Name : team2Name;
                string turnStr = $"Turno: {activeTeamName}";
                float turnW = MedirAnchoTexto(turnStr, turnFontSize);
                DibujarTexto(turnStr, turnBox.X + (turnBox.Width - turnW) / 2f, turnBox.Y + (turnBox.Height - turnFontSize) / 2f, turnFontSize, Color.White);
            }

            // 7. Leyenda de Controles
            float helpFontSize = H / 38f;
            string helpText = "Controles: [1-5] Revelar | [X] Strike | [T] Cambiar Equipo | [A] Sumar Puntos | [N] Siguiente | [R] Rebarajar";
            float helpW = MedirAnchoTexto(helpText, helpFontSize);
            DibujarTexto(helpText, (W - helpW) / 2f, H * 0.94f, helpFontSize, new Color(255, 235, 180, 255));
        }

        // --- DIBUJO DE LA INTERFAZ SECCIÓN RÁPIDA ---
        static void DrawFastMoneyUI()
        {
            int W = Raylib.GetScreenWidth();
            int H = Raylib.GetScreenHeight();

            // 0. Fondo Escalado
            if (Raylib.IsTextureValid(bgTexture))
            {
                Rectangle src = new Rectangle(0, 0, bgTexture.Width, bgTexture.Height);
                Rectangle dest = new Rectangle(0, 0, W, H);
                Raylib.DrawTexturePro(bgTexture, src, dest, Vector2.Zero, 0.0f, Color.White);
            }

            // Título de la Sección
            string subTitle = (estadoActual == ModoJuego.SeccionRapida_Participante1) ? "SECCIÓN RÁPIDA - PARTICIPANTE 1 (25s)" :
                               (estadoActual == ModoJuego.SeccionRapida_Participante2) ? "SECCIÓN RÁPIDA - PARTICIPANTE 2 (30s)" : "¡RESULTADO FINAL SECCIÓN RÁPIDA!";

            float titleW = MedirAnchoTexto(subTitle, 26f);
            DibujarTexto(subTitle, (W - titleW) / 2f, 15f, 26f, Color.Gold);

            string winnerName = (winningTeam == 1) ? team1Name : team2Name;
            DibujarTexto($"EQUIPO EN JUEGO: {winnerName}", 30f, 15f, 20f, Color.SkyBlue);

            Color timerColor = (timerFastMoney <= 5.0f && timerActive) ? Color.Red : Color.Yellow;
            string timeStr = $"TIEMPO: {(int)timerFastMoney}s";
            float timeW = MedirAnchoTexto(timeStr, 24f);
            DibujarTexto(timeStr, W - timeW - 30f, 15f, 24f, timerColor);

            // Tablero de 5 Preguntas
            float startY = 60f;
            float rowH = (H - 150f) / 5f;

            for (int i = 0; i < 5; i++)
            {
                Rectangle rowBox = new Rectangle(30f, startY + i * rowH, W - 60f, rowH - 6f);
                DibujarMarcoDoradoGradient(rowBox, 0.15f, 12);

                string qText = (i < activeFastQuestions.Count) ? activeFastQuestions[i].Text : "...";
                string qLabel = $"P{i + 1}: {qText}";
                DibujarTexto(qLabel, rowBox.X + 15f, rowBox.Y + 6f, 18f, Color.White);

                // Respuesta P1
                string p1Res = string.IsNullOrEmpty(fastAnswers[i].AnswerTextP1) ? "..." : $"{fastAnswers[i].AnswerTextP1} ({fastAnswers[i].PointsP1} pts)";
                DibujarTexto($"P1: {p1Res}", rowBox.X + 15f, rowBox.Y + 30f, 18f, Color.White);

                // Respuesta P2
                if (estadoActual == ModoJuego.SeccionRapida_Participante2 || estadoActual == ModoJuego.ResultadoFinal)
                {
                    string p2Res = string.IsNullOrEmpty(fastAnswers[i].AnswerTextP2) ? "..." : $"{fastAnswers[i].AnswerTextP2} ({fastAnswers[i].PointsP2} pts)";
                    DibujarTexto($"P2: {p2Res}", rowBox.X + (rowBox.Width / 2f), rowBox.Y + 30f, 18f, Color.White);
                }
            }

            // Leyenda de Controles Sección Rápida
            string fastHelpText = "Controles: [1-8] Registrar Respuesta | [0] o [X] Error / Paso (0 pts)";
            float fastHelpW = MedirAnchoTexto(fastHelpText, 18f);
            DibujarTexto(fastHelpText, (W - fastHelpW) / 2f, H - 80f, 18f, new Color(255, 235, 180, 255));

            // Marcador Total de Puntos (Meta: 100 PTS)
            Rectangle totalBox = new Rectangle(W * 0.3f, H - 55f, W * 0.4f, 48f);
            Color totalBgColor = (totalFastMoneyPoints >= 100) ? new Color(30, 140, 30, 230) : new Color(140, 30, 30, 230);
            DibujarMarcoDoradoGradient(totalBox, 0.25f, 12, totalBgColor);

            string scoreText = $"TOTAL: {totalFastMoneyPoints} / 100 PTS";
            float scoreW = MedirAnchoTexto(scoreText, 26f);
            DibujarTexto(scoreText, totalBox.X + (totalBox.Width - scoreW) / 2f, totalBox.Y + (totalBox.Height - 26f) / 2f, 26f, Color.White);
        }
    }
}
