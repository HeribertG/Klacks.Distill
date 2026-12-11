# Distill on a company server

A company can run Distill on its own server. Then every person has an instance of their own: their own address (for example anna.distill.company.com), their own login with password and passkey or authenticator app, their own sources, notes and settings, and their own database. No instance can read the data of another instance. This holds between the instances, not towards the company's IT: whoever runs the server can reach every instance on it, and all backups of a server are encrypted for one and the same backup key, so whoever holds that key can read the backups of every instance. The backup of an instance's key ring also contains the password of the certificate that protects it. A person with two instances (for example a personal one and, later, a team one) has two logins.

The company's IT runs the server with a command line tool. It creates and removes instances, shows the one-time setup link of a new instance, resets the sign-in of an instance when a person is locked out, makes backups and installs updates. All instances on a server always run the same Distill version; an update stops them for a short time and is switched back automatically for all of them when one instance does not start. Creating or removing an instance can interrupt the other instances for a few seconds.

Every instance runs in the internet mode, also when the server is only reachable inside the company network: signing in always needs the second way (passkey or authenticator app), and the setup needs the setup link from the IT.

AI providers: the IT can store the company's AI key in every instance and lock the AI provider settings. When they are locked, the AI settings show the providers with a note that the IT set them; nobody can add, change, delete or discover providers there. Updating the models of a provider, choosing the default model and switching models on or off still work. Each instance keeps its own daily token budget. Only the IT can lift the lock, on the server.

Speech input and spoken replies use one speech service on the company server that all instances share; recordings are not stored there. When the IT updates or restarts it, speech is unavailable for a moment for everybody.

When a person leaves, the IT removes the instance; a backup is made first, and the company decides who receives it. Distill cannot move notes from one instance into another.
