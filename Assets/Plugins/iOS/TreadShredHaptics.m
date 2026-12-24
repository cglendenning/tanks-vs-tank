@import CoreHaptics;
@import UIKit;

int TreadShredHapticsSupported(void)
{
    return CHHapticEngine.capabilitiesForHardware.supportsHaptics ? 1 : 0;
}

void TreadShredHapticsPulse(int pulse)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        UIImpactFeedbackStyle style = UIImpactFeedbackStyleMedium;
        if (pulse == 1)
            style = UIImpactFeedbackStyleHeavy;
        else if (pulse == 2)
            style = UIImpactFeedbackStyleLight;
        UIImpactFeedbackGenerator *generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:style];
        [generator prepare];
        [generator impactOccurred];
    });
}
