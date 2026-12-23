using System;
using System.Collections.Generic;
using Keepers.Core;

namespace Keepers.Game
{
    /// <summary>История в картинках: в начале пути и после боссов. Каждый кадр показываем один раз, пропустить можно всегда.</summary>
    public sealed partial class BattleView
    {
        const string StoryScreen = "story";

        /// <param name="frames">Кадры; null — их нет, сразу идём дальше.</param>
        void PlayScene(List<StoryFrame> frames, Action done)
        {
            if (frames == null) { done(); return; }
            SaveMeta(); OpenScreen(StoryScreen);
            var stage = Ui.Rect("Stage", screens).Place(0, 0, 1, 1);
            new StoryScene(stage, Center(), frames, vfx, () => sfx.Play("click"), who => Voice(who), done);
        }
    }
}
