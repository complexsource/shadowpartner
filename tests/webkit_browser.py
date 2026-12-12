"""Use a local WebKit installation or the isolated Playwright testing service."""
import os


def launch(runtime):
    address = os.environ.get("ECHO_WEBKIT_WS")
    if address:
        return runtime.webkit.connect(address, expose_network="<loopback>")
    return runtime.webkit.launch()
