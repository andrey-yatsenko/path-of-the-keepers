#import <UIKit/UIKit.h>

// Короткий толчок: 0 — лёгкий, 1 — средний, 2 — тяжёлый. Генераторы готовим один раз, чтобы отклик был без задержки.
extern "C" void KeepersHaptic(int style)
{
    static UIImpactFeedbackGenerator *generators[3];
    if (style < 0 || style > 2) return;
    if (generators[style] == nil)
    {
        const UIImpactFeedbackStyle styles[] = { UIImpactFeedbackStyleLight, UIImpactFeedbackStyleMedium, UIImpactFeedbackStyleHeavy };
        generators[style] = [[UIImpactFeedbackGenerator alloc] initWithStyle:styles[style]];
    }
    [generators[style] impactOccurred];
    [generators[style] prepare];
}
