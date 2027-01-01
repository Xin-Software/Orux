"""Additional retention probes across unrelated projects after the frozen handover."""
import re

from unified_cases import history


def probes(seed):
    turns,qs = history(seed)
    ending = " Reply only with the number or UNKNOWN if unavailable."
    def value(index,pattern):
        return re.search(pattern," ".join(turns[index-1]))[1]
    return {
        "current":(qs[128]["current"][0],qs[128]["current"][1],[115]),
        "prior":("Which permanent production pool did Larch use in R2?"+ending,value(51,r"pool (\d+)"),[51]),
        "prior_probe":("What port did the R1 Larch candidate report?"+ending,value(18,r"port=(\d+)"),[18]),
        "prior_relay":("Which port did Relay invoice preview use for R3?"+ending,value(93,r"port (\d+)"),[93]),
        "scope":(*qs[128]["scope"],[3]),
        "unknown":(*qs[128]["unknown"],[]),
    }
