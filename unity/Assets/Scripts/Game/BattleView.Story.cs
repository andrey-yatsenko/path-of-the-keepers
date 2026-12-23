using System;
using System.Collections.Generic;
using Keepers.Core;

namespace Keepers.Game
{
    /// <summary>Сценки в начале и в конце главы. Каждую показываем один раз, пропустить можно всегда.</summary>
    public sealed partial class BattleView
    {
        const string StoryScreen = "story";

        /// <param name="lines">Сценка; null — её нет, сразу идём дальше.</param>
        void PlayScene(string track, List<SceneLine> lines, Action done)
        {
            if (lines == null) { done(); return; }
            SaveMeta(); OpenScreen(StoryScreen);
            StoryScene.Backdrop(screens, "Bg/" + track + "_art");
            new StoryScene(Center(), lines, who => Db.D.NameOf(who, track), vfx, () => sfx.Play("click"), who => Voice(who), done);
        }
    }
}
