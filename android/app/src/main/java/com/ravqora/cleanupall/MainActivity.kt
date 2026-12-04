package com.ravqora.cleanupall

import android.content.Intent
import android.os.Bundle
import android.os.Environment
import android.os.StatFs
import android.provider.Settings
import androidx.appcompat.app.AppCompatActivity
import com.ravqora.cleanupall.databinding.ActivityMainBinding
import java.io.File

class MainActivity : AppCompatActivity() {
    private lateinit var b: ActivityMainBinding
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        b = ActivityMainBinding.inflate(layoutInflater)
        setContentView(b.root)
        b.clearCacheBtn.setOnClickListener { clearAppCache() }
        b.openStorageBtn.setOnClickListener { startActivity(Intent(Settings.ACTION_INTERNAL_STORAGE_SETTINGS)) }
        refresh()
    }

    private fun refresh() {
        val stat = StatFs(Environment.getDataDirectory().path)
        val total = stat.blockCountLong * stat.blockSizeLong
        val avail = stat.availableBlocksLong * stat.blockSizeLong
        val used = (total - avail).coerceAtLeast(0)
        val cache = cacheDir.walkTopDown().filter { it.isFile }.map { it.length() }.sum()
        b.storageText.text = buildString {
            appendLine("Internal storage")
            appendLine("Total: ${fmt(total)}")
            appendLine("Used: ${fmt(used)}")
            appendLine("Available: ${fmt(avail)}")
            appendLine()
            appendLine("App cache (accessible): ${fmt(cache)}")
        }
    }

    private fun clearAppCache() {
        val before = cacheDir.walkTopDown().filter { it.isFile }.map { it.length() }.sum()
        val deleted = cacheDir.deleteRecursively()
        cacheDir.mkdirs()
        refresh()
        val after = cacheDir.walkTopDown().filter { it.isFile }.map { it.length() }.sum()
        b.resultText.text = "Cache clear requested. Deleted=$deleted. Freed approx ${fmt((before-after).coerceAtLeast(0))}."
    }

    private fun fmt(bytes: Long): String {
        val gb = 1024.0*1024*1024
        val mb = 1024.0*1024
        return when {
            bytes >= gb -> String.format("%.2f GB", bytes/gb)
            bytes >= mb -> String.format("%.1f MB", bytes/mb)
            else -> "$bytes B"
        }
    }
}
