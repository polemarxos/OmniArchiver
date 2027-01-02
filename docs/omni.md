# Using .omni from other programs

Everything here belongs to engine 0.7.0, which comes with OmniArchiver 1.5.0. **The engine is experimental:** before its version 1.0 the format and these functions may still change, and then older archives may need the older engine.

There are three ways, from the easiest to the one that gives the most.

## 1. Start OmniArchiver.exe

It shows its own progress window and ends when the work is done. When it has a question (a password, files that exist already) or something went wrong, it waits for the user first. Exit code 0 = it was done, 1 = it was not. Without any window: 2 and 3.

| | |
|---|---|
| `OmniArchiver.exe --pack omni:1 <files and folders>` | New archive next to the first file. `omni:0` no compression, `omni:1` Fast, `omni:2` Normal, `omni:3` Highest. Other formats work the same way: `zip:2`, `7z:4`, `tar.zst:2` … (0 to 4) |
| `OmniArchiver.exe --extract <archives>` | Unpacks next to the archive, in a folder of its own only when it needs one |
| `OmniArchiver.exe --extract-to <archives>` | Asks where first |
| `OmniArchiver.exe <archive>` | Opens it in the window |

Calls with one file each that come within half a second of each other, with the same switches, become one job: that is how the right-click menu works. Put all the files in one call instead.

## 2. VB.NET and C#: engine.dll with OmniEngine.vb

`engine.dll` (Windows x64, needs nothing else) is in the folder `tools\omni` of the installed program and in [installer/bin](../installer/bin). [OmniEngine.vb](../OmniArchiver/Core/OmniEngine.vb) wraps it; add it to a VB project, or to a VB class library that a C# project uses. `engine.dll` goes next to your program.

```vb
Dim job As New OmniEngine.Job(), o = OmniEngine.Defaults()
o.Level = OmniEngine.Level.Normal : o.Password = "secret" : o.Recovery = 5
' path on the disk, and the name inside with "/"
Dim missed = OmniEngine.Pack("C:\new.omni", {("C:\photos\1.jpg", "photos/1.jpg"), ("C:\plan.txt", "plan.txt")}, o, job)

Using a As New OmniEngine.Archive("C:\new.omni", "secret")
    For Each e In a.Entries : Console.WriteLine($"{e.Name}  {e.Size}") : Next
    Dim bad = a.Extract("C:\out", New OmniEngine.Job())
End Using
```

`Pack` on an archive that exists adds to it. There are also `Test`, `Delete`, `Rename`, `SetComment` and `Repair`. A job runs on the thread that called it; from another thread, such as a window's timer, ask `job.Progress()` and `job.RemainingSeconds()`, or call `job.Pause()`, `job.Resume()` and `job.RequestStop()`. What goes wrong comes as `EngineException` with one of the codes below.

## 3. Any other language: the plain C functions

Calling convention: the usual one of Windows x64. All text is UTF-8 and ends with a zero byte. Functions that give text take a buffer and its size. Dates are Windows FILETIME (100 ns since 1601, UTC).

```c
/* archives */
void*   oa_open(const char* path, const char* password, char* error, int n);   /* NULL = failed, error holds the code */
void    oa_close(void* archive);
int     oa_count(void* archive);
int     oa_item(void* archive, int i, char* name, int n, int* is_folder, int64_t* size, int64_t* packed, int64_t* modified);
int     oa_encrypted(void* archive);
int     oa_level(void* archive);      /* 0-3, -1 = not known */
int     oa_solid(void* archive);      /* 0-2, -1 = not known */
int     oa_recovery(void* archive);   /* percent */
int     oa_comment(void* archive, char* text, int n);

/* a job: make one for each call below, free it afterwards */
void*   oa_job(void);
void    oa_job_free(void* job);
int     oa_progress(void* job, int64_t* total, int64_t* done, int64_t* written, char* file, int n);   /* thousandths */
double  oa_remaining(void* job);      /* seconds, -1 = not known yet */
void    oa_pause(void* job, int on);
void    oa_stop(void* job);
int     oa_result(void* job, char* error, int n, char* files_with_problems, int w);

/* work; 0 = fine, 1 = failed (see oa_result) */
int     oa_write(void* job, const char* target, void* old_archive, const uint8_t* keep, const char* files,
                 int level, int solid, int check, int recovery, int threads, const char* password, const char* comment);
int     oa_extract(void* job, void* archive, const uint32_t* which, int count, const char* folder, const char* strip,
                   int existing, int threads);      /* 2 = done, but some files had a problem; folder "" = only test */
int64_t oa_repair(void* job, const char* damaged, const char* target);   /* repaired sectors, -1 = failed */
int     oa_rename(void* job, void* archive, const char* pairs);          /* old name \n new name \n ... */
int     oa_set_comment(void* job, void* archive, const char* text);
```

- `files`: path on the disk, line feed, name in the archive with `/`, line feed, and so on.
- `level` 0 none, 1 fast, 2 normal, 3 highest. `solid` 0 every file by itself, 1 alike files together, 2 the same in the largest blocks. `check` 1 = every block is unpacked and compared at once; leave it on. `threads` 0 = all cores.
- `old_archive` and `keep` are for changing an archive (`keep`: one byte for each old item). NULL for a new one.
- `existing` 0 keep the old file, 1 replace it, 2 keep both.
- After a change close the archive and open it again.

The same in Python:

```python
import ctypes
e = ctypes.CDLL(r"C:\path\to\engine.dll")
for f in ("oa_open", "oa_job"): getattr(e, f).restype = ctypes.c_void_p
e.oa_remaining.restype = ctypes.c_double
P, text = ctypes.c_void_p, lambda s: s.encode("utf-8")

def problem(job):
    code = ctypes.create_string_buffer(256)
    e.oa_result(P(job), code, 256, None, 0)
    return code.value.decode("utf-8")

# pack: pairs of lines, the file on the disk and its name in the archive
job = e.oa_job()
files = "photos/1.jpg\nphotos/1.jpg\nplan.txt\nplan.txt\n"
if e.oa_write(P(job), text("new.omni"), None, None, text(files), 2, 1, 1, 0, 0, text("password"), None):
    raise SystemExit(problem(job))
e.oa_job_free(P(job))

# unpack everything
code = ctypes.create_string_buffer(256)
archive = e.oa_open(text("new.omni"), text("password"), code, 256)
if not archive: raise SystemExit(code.value.decode())
job = e.oa_job()
if e.oa_extract(P(job), P(archive), None, 0, text("out"), None, 1, 0) == 1:
    raise SystemExit(problem(job))
e.oa_job_free(P(job)); e.oa_close(P(archive))
```

### Codes

`password` wrong password · `damaged` · `notours` not an .omni archive · `newer` made with a newer engine · `old` made with an early trial format · `open` can't be read · `memory` · `write` disk full or gone · `create` can't write there · `replace` the old archive is in use · `norecord` no recovery record · `toomuch` more damage than the record repairs · `notfound` · `name` · `exists` · `stopped`

## Good to know

- A file is .omni if `oa_open` says so; don't rely on the ending alone.
- Extracting from Normal and Highest takes about as long, and as much memory, as packing.
- OmniArchiver's own code, `OmniEngine.vb` included, is MIT. `engine.dll` is not open source. If you want to ship it with a program of yours, [ask first](https://github.com/polemarxos/OmniArchiver/issues).
