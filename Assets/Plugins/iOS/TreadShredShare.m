@import UIKit;

UIViewController *UnityGetGLViewController(void);

static UIWindow *shareWindow;

static void TreadShredRotate(UIViewController *screen, UIInterfaceOrientationMask orientations)
{
    if (@available(iOS 16.0, *)) {
        [screen setNeedsUpdateOfSupportedInterfaceOrientations];
        UIWindowSceneGeometryPreferencesIOS *preferences = [[UIWindowSceneGeometryPreferencesIOS alloc] initWithInterfaceOrientations:orientations];
        [screen.view.window.windowScene requestGeometryUpdateWithPreferences:preferences errorHandler:^(NSError *error) {
            NSLog(@"[Challenge] The screen did not rotate: %@", error.localizedDescription);
        }];
    } else {
        [UIViewController attemptRotationToDeviceOrientation];
    }
}

@interface TreadShredPortraitScreen : UIViewController
@end

@implementation TreadShredPortraitScreen
- (UIInterfaceOrientationMask)supportedInterfaceOrientations { return UIInterfaceOrientationMaskPortrait; }
- (BOOL)prefersStatusBarHidden { return YES; }
@end

@interface TreadShredShareSheet : UIActivityViewController
@end

@implementation TreadShredShareSheet
- (void)viewDidDisappear:(BOOL)animated
{
    [super viewDidDisappear:animated];
    if (!self.isBeingDismissed && self.presentingViewController != nil)
        return;
    UIViewController *game = UnityGetGLViewController();
    [game.view.window makeKeyAndVisible];
    shareWindow.hidden = YES;
    shareWindow = nil;
    TreadShredRotate(game, UIInterfaceOrientationMaskLandscape);
}
@end

void TreadShredOpenShareSheet(const char *message)
{
    if (shareWindow != nil)
        return;
    UIViewController *screen = [TreadShredPortraitScreen new];
    screen.view.backgroundColor = UIColor.blackColor;
    shareWindow = [[UIWindow alloc] initWithWindowScene:UnityGetGLViewController().view.window.windowScene];
    shareWindow.rootViewController = screen;
    [shareWindow makeKeyAndVisible];
    TreadShredRotate(screen, UIInterfaceOrientationMaskPortrait);

    UIActivityViewController *sheet = [[TreadShredShareSheet alloc] initWithActivityItems:@[@(message)] applicationActivities:nil];
    UIPopoverPresentationController *popover = sheet.popoverPresentationController;
    popover.sourceView = screen.view;
    popover.sourceRect = CGRectMake(CGRectGetMidX(screen.view.bounds), CGRectGetMidY(screen.view.bounds), 1, 1);
    popover.permittedArrowDirections = 0;
    [screen presentViewController:sheet animated:YES completion:nil];
}
