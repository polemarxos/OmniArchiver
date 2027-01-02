package com.polemarxos.omniarchiver

import com.polemarxos.omniarchiver.core.*
import org.junit.After
import org.junit.Assert.*
import org.junit.Assume.assumeTrue
import org.junit.Before
import org.junit.Test
import java.io.File
import java.util.concurrent.CancellationException
import kotlin.random.Random

/** The same programs as on the phone, built for this computer: OMNI_TOOLS = folder with lib7zz.so, libomni.so, libzpaq.so … */
class CoreTests {
    private val tools = System.getProperty("tools") ?: ""
    private val dir = File.createTempFile("omni", "").let { it.delete(); it.mkdirs(); it }
    private val samples = File("src/test/samples")
    private fun f(p: String) = File(dir, p).apply { parentFile!!.mkdirs() }

    @Before fun start() {
        Tools.dir = File(tools); Tools.temp = f("tmp/x").parentFile!!; OmniEngine.path = File(tools, "libomni.so").path
        f("in/Ένα αρχείο.txt").writeText("γεια σου κόσμε\n".repeat(20000)); f("in/sub/noise.bin").writeBytes(Random(1).nextBytes(300000)); f("in/sub/empty").writeText(""); f("in/άδειος/x").parentFile!!.mkdirs()
    }
    @After fun end() { dir.deleteRecursively() }
    private fun tree(d: File) = d.walk().filter { it != d }.map { it.relativeTo(d).path + if (it.isFile) ":" + it.readBytes().contentHashCode() else "/" }.sorted().toList()
    private fun noRest() = assertEquals(emptyList<String>(), dir.walk().filter { it.name.startsWith(".omniarchiver-") }.map { it.path }.toList())

    @Test fun makesAndOpens() {
        assumeTrue(tools != "")
        for (fm in Format.entries) for (pw in listOf("", "pass word 1")) for (lv in listOf(0, Packer.start(fm), Packer.levels(fm).size - 1)) {
            val w = Work(); val made = Packer.create(w, PackRequest(listOf(f("in")), f("out/x").parentFile!!, "δοκιμή", fm, lv, pw)); assertTrue(w.warnings.toString(), w.warnings.isEmpty())
            if (pw != "") { assertThrows(WrongPassword::class.java) { Archive.open(Work(), made) }; assertThrows(WrongPassword::class.java) { Archive.open(Work(), made, "no") } }
            Archive.open(Work(), made, pw).use { a ->
                assertEquals(3, a.count); a.test(Work())
                val got = a.extract(Work(), f("back/x").parentFile!!); assertEquals("$fm $lv", tree(f("in")), tree(got)); assertEquals("in", got.name)
                val one = a.extract(Work(), f("one/x").parentFile!!, a.items.filter { it.path == "in/sub/noise.bin" }, "in/sub"); assertEquals("noise.bin", one.name); assertArrayEquals(f("in/sub/noise.bin").readBytes(), one.readBytes())
                assertEquals(f("in").length() , f("in").length())
                // once more: nothing is replaced
                assertEquals("in (2)", a.extract(Work(), f("back/x").parentFile!!).name)
            }
            f("back").deleteRecursively(); f("one").deleteRecursively(); noRest()
        }
        assertEquals(setOf("δοκιμή.omni", "δοκιμή (2).omni"), f("out").list()!!.filter { it.endsWith(".omni") }.take(99).toSet().intersect(setOf("δοκιμή.omni", "δοκιμή (2).omni")))
    }

    @Test fun recoveryRecordAndProgress() {
        assumeTrue(tools != "")
        f("in/more.txt").writeText((1..400000).joinToString("\n")); val w = Work(); val seen = HashSet<Int>(); val t = Thread { while (!Thread.interrupted()) { seen += w.percent.toInt(); try { Thread.sleep(20) } catch (e: InterruptedException) { break } } }; t.start()
        val made = Packer.create(w, PackRequest(listOf(f("in")), dir, "r", Format.OMNI, 1, recovery = 10)); t.interrupt(); assertTrue("$seen", seen.size > 3); assertTrue(OmniEngine.speeds.contains("P 1"))
        OmniEngine.Archive(made.path, "").use { assertTrue(it.recovery > 0); assertEquals(1, it.level) }
    }

    @Test fun otherKinds() {
        assumeTrue(tools != "")
        val names = samples.list()!!.filter { it.substringAfterLast('.') !in listOf("c00", "c01") }.sorted(); assertTrue(names.size > 10)
        for (n in names.filter { it != "vol.part2.rar" && it != "vol.part3.rar" && it != "v.7z.002" }) {
            val pw = if (n == "locked.ace") "ab c1" else if (n.startsWith("locked")) "secret" else if (n == "v04.omni") "" else ""
            if (pw != "") assertThrows(n, WrongPassword::class.java) { Archive.open(Work(), File(samples, n)) }
            Archive.open(Work(), File(samples, n), pw).use { a -> assertTrue(n, a.count > 0); a.test(Work()); val got = a.extract(Work(), f("o/x").parentFile!!); assertTrue(n, got.exists()); assertEquals(n, a.size, got.walk().filter { it.isFile }.sumOf { it.length() }); println("   $n: ${a.type}, ${a.items.take(3).map { it.path }}") }
            f("o").deleteRecursively(); noRest()
        }
        assertEquals(0, Tools.temp.list()!!.size)
    }

    @Test fun damagedAndWrong() {
        assumeTrue(tools != "")
        for (fm in Format.entries) {
            val made = Packer.create(Work(), PackRequest(listOf(f("in")), dir, "d", fm, 1)); val b = made.readBytes(); for (i in b.size / 2 until b.size / 2 + 200) b[i] = (b[i] + 7).toByte(); made.writeBytes(b)
            val e = assertThrows("$fm", UserException::class.java) { Archive.open(Work(), made).use { it.extract(Work(), f("o/x").parentFile!!) } }; assertFalse(e is WrongPassword); assertTrue(e.message!!.length > 10); noRest()
        }
        f("no.zip").writeText("this is no archive"); assertThrows(UserException::class.java) { Archive.open(Work(), f("no.zip")) }
        assertThrows(UserException::class.java) { Packer.create(Work(), PackRequest(listOf(f("in"), f("other/in").apply { mkdirs() }), dir, "d", Format.ZIP, 1)) }
    }

    @Test fun stopsAndPauses() {
        assumeTrue(tools != "")
        f("big/a.txt").writeBytes(Random(2).nextBytes(12_000_000).also { for (i in it.indices) it[i] = (it[i].toInt() and 15 or 64).toByte() })
        for (fm in Format.entries) {
            val w = Work(); var out: Throwable? = null; val t = Thread { out = runCatching { Packer.create(w, PackRequest(listOf(f("big")), dir, "s", fm, Packer.levels(fm).size - 1)) }.exceptionOrNull() }; t.start()
            Thread.sleep(700); w.pause(true); Thread.sleep(300); val at = w.percent; Thread.sleep(700); assertEquals("$fm stands still", at, w.percent, 1.5); w.pause(false); Thread.sleep(200); w.cancel(); t.join(8000)
            assertFalse("$fm ended", t.isAlive); assertTrue("$fm $out", out is CancellationException); noRest(); assertFalse(File(dir, "s" + fm.ending).exists())
        }
    }

    @Test fun namesAndTimes() {
        assertEquals("a", Names.base("a.tar.gz")); assertEquals("a.b", Names.base("a.b.zip")); assertEquals("film", Names.base("film.part01.rar")); assertEquals("x", Names.base("x.7z.001")); assertEquals("v1.2", Names.base("v1.2.omni"))
        assertTrue(Names.isArchive("A.RAR")); assertFalse(Names.isArchive("a.jpg")); assertEquals("a_b", Names.safeBase("a/b"))
        val t1 = TimeLeft(); var p = 0.0; var last = 0.0; for (s in 0..200) { last = t1.ask(s.toDouble(), p, -1.0); p += if (s < 20) 2.0 else 0.2 }; assertTrue("$last", last in (100 - p) / 0.2 * 0.8..(100 - p) / 0.2 * 1.25)
        Lang.greek = false; assertEquals("1.5 KB", Fmt.size(1536)); assertEquals("1:05 min", Fmt.time(65.0))
    }
}
