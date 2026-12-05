"""The rig's server secret (kit 1.5.1: `serverSecret`, ProcessArguments.CONFIG_SERVER_SECRET).

Every server process of one deployment proves itself to the central's cluster port and the database manager's port with
one shared secret, and a build does not start a server without one of at least 16 characters. The rig has many ways to
start a server (the editor's Play, the split topology's build processes, the other machine's cell or spawner), so they
all take it from here: the `serverSecret` environment variable when the harness was started with a usable one, else a
random one kept in UserSettings/ServerMesh.RigSecret (git-ignored, made on first use), so two runs and a cell left
running on the other machine share it.

It goes to a process in its environment, never on a command line: the kit reads the variable, and a spawner hands it
to its cells the same way. It is a test rig's secret on a private network, kept in a plain file; it is not for a
deployment. The machines' clocks must be within CLOCK_LIMIT_S of each other, or the kit refuses the proof.

choose and clock_problem are pure (python -m unittest Tools/ServerMeshing/test_rigsecret.py).
"""
import os
import secrets

ENV = "serverSecret"
MINIMUM_LENGTH = 16          # ServerSecret.MinimumLength
CLOCK_LIMIT_S = 60           # ServerSecret.MaxClockDifferenceSeconds
FILE = os.path.join("UserSettings", "ServerMesh.RigSecret")


def usable(secret):
    """Whether the kit starts a server with this secret (trimmed, as the kit trims it)."""
    return bool(secret) and len(secret.strip()) >= MINIMUM_LENGTH


def choose(from_env, from_file, make):
    """(secret, save): the environment's when usable, else the file's when usable, else a new one from `make`, with
    `save` true when the file must be written."""
    if usable(from_env):
        return from_env.strip(), False
    if usable(from_file):
        return from_file.strip(), False
    return make(), True


def path(root):
    return os.path.join(root, FILE)


def value(root, environ=None):
    """The rig's secret for the checkout at `root` (see the module's text)."""
    environ = os.environ if environ is None else environ
    stored = None
    try:
        with open(path(root), encoding="utf-8") as f:
            stored = f.read()
    except OSError:
        pass
    secret, save = choose(environ.get(ENV), stored, lambda: secrets.token_hex(32))
    if save:
        os.makedirs(os.path.dirname(path(root)), exist_ok=True)
        with open(path(root), "w", encoding="utf-8", newline="") as f:
            f.write(secret + "\n")
    return secret


def clock_problem(offset_seconds, host):
    """What to tell the user when the other machine's clock is too far from this one's for the kit's proof (a margin
    is kept for the proof's own travel), or None."""
    if abs(offset_seconds) < CLOCK_LIMIT_S - 5:
        return None
    return (f"{host}'s clock is {abs(offset_seconds):.0f} s {'ahead of' if offset_seconds > 0 else 'behind'} this machine's: "
            f"the kit refuses a server whose clock is more than {CLOCK_LIMIT_S} s off (`{ENV}` proof). "
            f"Set both clocks (w32tm /resync) and start again.")
