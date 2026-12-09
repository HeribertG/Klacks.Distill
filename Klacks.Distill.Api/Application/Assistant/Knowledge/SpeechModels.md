# Speech models

Speech input and spoken replies need two models in the local speech service (Klacks.Stt): Parakeet turns speech into text, Supertonic is the voice. Nobody installs them by hand: when Distill starts and speech is not switched off, it asks Klacks.Stt which models are there and has it download the missing ones, the recognition model first. Nobody has to do anything, neither the owner nor an administrator.

How long: on the first start this takes a few minutes, depending on the internet connection (several hundred megabytes in total). Meanwhile the microphone and the voice say "Sprachmodelle werden geladen …" instead of an error, and the speech settings page shows the same in the state of the voice. When both models are there, speech works without a restart; the speech settings page shows "ready" after a refresh.

Without internet, or when Klacks.Stt is not running yet: the download fails, the page says that Distill tries again automatically, and Distill does try again by itself, first after 30 seconds, then with a growing wait of at most 6 hours, until it works. A restart of Distill starts a new attempt at once. Once both models are there Distill stops checking; if they are deleted later, restart Distill. With speech switched off nothing is downloaded; switching it on starts the download within about five minutes.

The models come from the sherpa-onnx project (converted from the originals), are checked against a fixed checksum and stay on the owner's own server or computer; recordings and spoken text never leave it for this. Nothing about the models goes to the model provider.

Licences: the models are not part of Distill and come with their own licences. Parakeet TDT 0.6B v3 is by NVIDIA under CC-BY-4.0. Supertonic 3 is by Supertone under the BigScience OpenRAIL-M licence, which contains use-based restrictions (Attachment A of the licence); they apply to every use of the voice, and speech made with it is computer-generated. Whoever runs Distill with speech uses the models under these licences. Both licences, with links to the full texts, are on the page "Lizenzen der verwendeten Bausteine" (footer link "Lizenz", then "Lizenzen der verwendeten Bausteine"), section "Sprachmodelle".

For an administrator: the manual installation is still possible as a fallback; it is described in the deployment guide of Distill.
