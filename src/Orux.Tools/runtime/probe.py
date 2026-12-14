"""Native MXC availability requires successful isolated interpreter startup."""

import os
import sys

if sys.platform == "linux" and os.path.exists("/etc/passwd"):
    sys.exit(1)
