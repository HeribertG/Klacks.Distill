# Spoken replies

The assistant can read its answers aloud, sentence by sentence while the answer streams in. The switch "read answers aloud" in the speech settings is on by default, but nothing is heard until the local speech service (Klacks.Stt) runs at the address entered in the speech settings and its voice model is installed. The voice model is installed once, by the owner, after he read and accepted its licence (OpenRAIL-M). The speech settings page shows whether the voice is ready, not installed or not reachable, and has a test icon that plays a sample sentence. The voice is chosen there too (ten voices, F1 is the default). The label is "computer-generated voice".

Local only: the text to speak goes from Distill's server to that local speech service and nowhere else. It never goes to the model provider or to any cloud voice, and there is no fallback to a cloud voice: when the voice is not ready, the answer stays text and the page says why. The audio is played from memory and never stored.

What is read: only answers of questions asked in this page view, never the history, never an error text. It reads the answer as shown, after the pseudonyms were put back with their real names. A token that could not be put back (NAME-0003 and the like) is never read out; it is spoken as "unknown" in the language of the voice. The language of the voice is the page language (de, en, fr, it); an answer in another language is read with that voice anyway.

Control: the stop icon next to the input ends the speech at once; so do starting the microphone, asking a new question and changing the page language. When the turn ends with an error or is stopped, the rest of the shown text is not read.
