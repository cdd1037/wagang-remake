"""Open saved programs for PyGhidra queries without starting a writable pre-save."""

from contextlib import contextmanager
from pathlib import Path

import pyghidra

ROOT = Path(__file__).resolve().parents[1]


@contextmanager
def read_only_program(project, name):
    from ghidra.framework.model import DomainFile
    from java.lang import Object

    file = project.getProjectData().getFile("/" + name)
    if file is None:
        raise FileNotFoundError(f"No saved program: {name}")
    consumer = Object()
    program = file.getReadOnlyDomainObject(consumer, DomainFile.DEFAULT_VERSION, pyghidra.task_monitor())
    try:
        yield program
    finally:
        program.release(consumer)


@contextmanager
def open_project():
    pyghidra.start()
    project = pyghidra.open_project(ROOT / "project", "Wagang")
    try:
        yield project
    finally:
        project.close()
