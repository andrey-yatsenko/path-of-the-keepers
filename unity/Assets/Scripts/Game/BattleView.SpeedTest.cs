#if KEEPERS_SPEEDTEST
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Keepers.Core;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>
    /// Замер скорости на телефоне. Есть только в сборке «IosBuild -speedtest»: она ставится рядом с игрой и её сохранений не видит.
    /// Игра сама проходит титул, карту и бои одними и теми же ходами, поэтому прогоны до и после правки можно сравнивать.
    /// Итог — строки SPEED в журнале, в файле speed.txt и на экране.
    /// </summary>
    public sealed partial class BattleView
    {
        const float ScreenTime = 8, IdleTime = 12, PlayTime = 25, Settle = 2; // Settle — загрузка экрана, её в замер не берём
        static readonly (string track, int level, long seed)[] Fights = { ("chapter1", 7, 11), ("chapter3", 8, 22), ("chapter5", 7, 33), ("chapter8", 10, 44) };

        float worstSearch, worstTurn;
        readonly StringBuilder report = new StringBuilder();

        public void MeasureSpeed() => StartCoroutine(SpeedRun());

        IEnumerator SpeedRun()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            sfx.SetMuted(true); music.SetMuted(true); Options.Haptics.On = false;
            Write($"{SystemInfo.deviceModel}, экран {Screen.width}x{Screen.height}, {Screen.currentResolution.refreshRateRatio.value:0} Гц, сборка {Application.buildGUID}");

            TitleScreen(); yield return Watch("титул", ScreenTime);
            MapScreen(); yield return Watch("карта", ScreenTime);
            foreach (var f in Fights)
            {
                Fight(f.track, f.level, f.seed);
                yield return Watch($"{f.track} покой", IdleTime);
                var play = StartCoroutine(PlayAlone(f.track, f.level, f.seed));
                yield return Watch($"{f.track} бой", PlayTime);
                StopCoroutine(play); StopTurn();
                while (flying > 0) yield return null;
            }
            // Все главы подряд: сколько памяти остаётся занято после долгой игры.
            foreach (var chapter in Db.D.Chapters) { Fight(chapter.id, 1, 1); yield return new WaitForSecondsRealtime(3); }
            MapScreen(); yield return Watch("карта после всех глав", ScreenTime);

            System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "speed.txt"), report.ToString());
            Debug.Log("SPEED END");
            var text = Ui.Label("Speed", toastLayer, report.ToString(), 24, Color.white, TextAnchor.UpperLeft);
            text.rectTransform.Place(0.03f, 0.05f, 0.97f, 0.95f);
        }

        void Fight(string track, int level, long seed)
        {
            StopTurn(); run = meta.StartLevel(track, level); b = meta.NewBattle(run, new Rng(seed));
            ClearScreen(); CloseModal(); ClearNotes(); ShowLevel(BoardView.Move.Fall);
        }

        IEnumerator PlayAlone(string track, int level, long seed)
        {
            while (true)
            {
                yield return null;
                if (busy) continue;
                if (b.status != "play" || Overlay) { Fight(track, level, ++seed); continue; }
                int ready = heroes.FindIndex(h => h.ready);
                // Ход ищет только проверка, игрок его не ждёт: это время показываем отдельно от самого хода.
                float start = Time.realtimeSinceStartup; var move = ready < 0 ? Bot.BestMove(b) : null; float found = Time.realtimeSinceStartup;
                if (ready >= 0) UseHero(ready);
                else if (move is (Cell, Cell) m) TrySwap(m.Item1, m.Item2);
                worstSearch = Mathf.Max(worstSearch, found - start); worstTurn = Mathf.Max(worstTurn, Time.realtimeSinceStartup - found);
                yield return new WaitForSecondsRealtime(0.3f);
            }
        }

        IEnumerator Watch(string what, float seconds)
        {
            yield return new WaitForSecondsRealtime(Settle);
            var frames = new List<float>(8192); double cpu = 0, render = 0, gpu = 0; int timed = 0; float worstCpu = 0; var one = new FrameTiming[1];
            using var garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            using var memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            double trash = 0; worstSearch = worstTurn = 0;
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000); trash += garbage.LastValue;
                if (FrameTimingManager.GetLatestTimings(1, one) == 0) continue;
                timed++; cpu += one[0].cpuMainThreadFrameTime; render += one[0].cpuRenderThreadFrameTime; gpu += one[0].gpuFrameTime;
                worstCpu = Mathf.Max(worstCpu, (float)one[0].cpuMainThreadFrameTime);
            }
            float total = 0; int late = 0; foreach (float f in frames) { total += f; if (f > 25) late++; }
            frames.Sort(); timed = Mathf.Max(1, timed);
            Write($"{what}: {frames.Count * 1000 / total:0.0} к/с, кадр 99% {frames[(int)(frames.Count * 0.99f)]:0.0} мс, худший {frames[frames.Count - 1]:0} мс, дольше 25 мс {late} из {frames.Count}; " +
                $"процессор {cpu / timed:0.00} мс (худший {worstCpu:0.0}), отрисовка {render / timed:0.00} мс, видео {gpu / timed:0.00} мс; " +
                $"мусор {trash / frames.Count / 1024:0.0} КБ/кадр, память {memory.LastValue / 1048576f:0} МБ, картинки {Texture.currentTextureMemory / 1048576f:0} МБ; " +
                $"поиск хода до {worstSearch * 1000:0.0} мс, ход до {worstTurn * 1000:0.0} мс");
        }

        void Write(string line) { report.AppendLine(line); Debug.Log("SPEED " + line); }
    }
}
#endif
