"""Measure complete recall values and repeated identity within each answer."""
from collections import Counter
import json


class Retrieval:
    def __init__(self):
        self.bytes = Counter()
        self.docs = Counter()
        self.events = Counter()
        self.previews = 0

    def add(self, value):
        for key, field in value.items():
            self.bytes[key] += len(json.dumps(field, ensure_ascii=False, separators=(",", ":")).encode())
        for doc in value.get("documents") or []:
            self.previews += int("open" in doc)
            self.docs[doc["id"], doc["revision"], "open" in doc] += 1
        rows = value.get("experience")
        for row in rows if isinstance(rows, list) else [rows]:
            if isinstance(row, dict) and row.get("eventId"):
                self.events[row["eventId"]] += 1

    def stats(self):
        return dict(fieldBytes=dict(self.bytes), previews=self.previews,
                    repeatDocuments=self.docs.total()-len(self.docs),
                    repeatExperiences=self.events.total()-len(self.events))
