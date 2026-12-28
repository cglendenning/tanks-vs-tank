@import UIKit;

UIViewController *UnityGetGLViewController(void);

void TreadShredOpenShareSheet(const char *message)
{
    UIViewController *screen = UnityGetGLViewController();
    UIActivityViewController *sheet = [[UIActivityViewController alloc] initWithActivityItems:@[@(message)] applicationActivities:nil];
    UIPopoverPresentationController *popover = sheet.popoverPresentationController;
    popover.sourceView = screen.view;
    popover.sourceRect = CGRectMake(CGRectGetMidX(screen.view.bounds), CGRectGetMidY(screen.view.bounds), 1, 1);
    popover.permittedArrowDirections = 0;
    [screen presentViewController:sheet animated:YES completion:nil];
}
