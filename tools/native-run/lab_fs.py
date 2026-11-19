"""Filesystem safety helpers bounded to Lab .build/ without following reparse points."""
from pathlib import Path
import os
import shutil
import stat


def is_reparse_point(path: Path) -> bool:
    if path.is_symlink() or (hasattr(os.path, "isjunction") and os.path.isjunction(path)):
        return True
    try:
        attrs = getattr(os.lstat(path), "st_file_attributes", 0)
        return bool(attrs & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400))
    except OSError:
        return False


def ensure_clean_build_dir(raw_output: str | Path, lab_root: Path, error_message: str | None = None) -> Path:
    raw_path = Path(os.path.abspath(os.fspath(raw_output)))
    if os.path.lexists(raw_path) and is_reparse_point(raw_path):
        raise RuntimeError(f"Refusing reparse point output: {raw_path}")
    resolved = raw_path.resolve()
    build_root = (lab_root / ".build").resolve()
    if not resolved.is_relative_to(build_root) or resolved == build_root:
        raise RuntimeError(error_message or f"Output must be inside Lab .build: {resolved}")
    if os.path.lexists(resolved):
        if is_reparse_point(resolved):
            raise RuntimeError(f"Refusing reparse point output: {resolved}")
        shutil.rmtree(resolved)
    return resolved
