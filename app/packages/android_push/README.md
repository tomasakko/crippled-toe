# android_push

Firebase Cloud Messaging for the Crippled Toe app, **Android only**. The official `firebase_core` plugin also
builds for Windows, where it downloads the ~960 MB Firebase C++ SDK; this plugin keeps desktop builds free of it.

`AndroidPush.start()` creates the `price_alerts` notification channel, asks for the notification permission
(Android 13+) and returns the FCM registration token, or null when Firebase isn't set up (no
`android/app/google-services.json`) or on any other platform. Background notifications are shown by the FCM SDK.
