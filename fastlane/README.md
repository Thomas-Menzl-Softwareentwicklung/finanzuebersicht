fastlane documentation
----

# Installation

Make sure you have the latest version of the Xcode command line tools installed:

```sh
xcode-select --install
```

For _fastlane_ installation instructions, see [Installing _fastlane_](https://docs.fastlane.tools/#installing-fastlane)

# Available Actions

## iOS

### ios render_store_screenshots

```sh
[bundle exec] fastlane ios render_store_screenshots
```

Render localized iPhone/iPad store screenshots from existing raw captures

### ios render_store_screenshots_mac

```sh
[bundle exec] fastlane ios render_store_screenshots_mac
```

Render localized Mac store screenshots from existing raw captures

### ios screenshots

```sh
[bundle exec] fastlane ios screenshots
```

Capture raw App Store screenshots (3 devices × 4 locales) and render captions

### ios screenshots_mac

```sh
[bundle exec] fastlane ios screenshots_mac
```

Capture Mac Catalyst screenshots (4 locales, 16:10) into fastlane/screenshots-mac/

### ios upload_listing

```sh
[bundle exec] fastlane ios upload_listing
```

Upload listing texts and iOS screenshots to App Store Connect (no binary, no review)

### ios upload_listing_text

```sh
[bundle exec] fastlane ios upload_listing_text
```

Upload listing texts only (no screenshots, no binary, no review)

### ios upload_listing_mac

```sh
[bundle exec] fastlane ios upload_listing_mac
```

Upload listing texts and Mac screenshots to the Mac App Store listing (no binary, no review)

### ios upload_listing_text_mac

```sh
[bundle exec] fastlane ios upload_listing_text_mac
```

Upload Mac listing texts only (no screenshots)

### ios upload_listing_all

```sh
[bundle exec] fastlane ios upload_listing_all
```

Upload iOS listing+screenshots then Mac listing texts

### ios upload_listing_text_all

```sh
[bundle exec] fastlane ios upload_listing_text_all
```

Upload iOS+Mac listing texts only (no screenshots)

### ios release_check

```sh
[bundle exec] fastlane ios release_check
```

Final read-only check before submitting for review: ASC builds, texts and screenshots vs develop (iOS + Mac)

Options: ipa:<path> mac_pkg:<path> version:<1.28.10> sheets:<dir>. Nothing in ASC is changed.

### ios upload_ipa

```sh
[bundle exec] fastlane ios upload_ipa
```

Upload the Store IPA to App Store Connect / TestFlight (API key, no Transporter.app, no review)

----

This README.md is auto-generated and will be re-generated every time [_fastlane_](https://fastlane.tools) is run.

More information about _fastlane_ can be found on [fastlane.tools](https://fastlane.tools).

The documentation of _fastlane_ can be found on [docs.fastlane.tools](https://docs.fastlane.tools).
