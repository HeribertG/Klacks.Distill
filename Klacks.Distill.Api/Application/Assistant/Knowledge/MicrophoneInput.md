# Microphone input

The microphone icon in the assistant bar lets the owner speak a question. It appears only when speech recognition is ready: the local speech service (Klacks.Stt, with its recognition model) is set up in the speech settings and answers.

Click the icon to start recording, click it again to stop; the recording also stops by itself after 30 seconds, and Esc cancels without sending anything. While recording, the icon shows a level meter. The recording goes only to the owner's local speech service (the recognition model Parakeet runs there), is never stored and never goes to the model provider.

The recognised text lands in the input field of the bar and is only sent to the assistant when the owner sends it, so a misheard word can be corrected first. The language of the recognition is the page language (de, en, fr, it). The microphone itself is the one chosen in the profile's microphone test (the system default when none was chosen). If the browser has no permission for the microphone, the page says so.
