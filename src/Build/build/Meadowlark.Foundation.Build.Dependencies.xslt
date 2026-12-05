<?xml version="1.0" encoding="utf-8"?>
<!--
  Writes a nuspec's dependencies and framework references one per line, so two packages' lists compare as lines.
  Matched by local name, because the nuspec namespace differs between NuGet versions.
-->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="text" encoding="utf-8" />

  <xsl:template match="/">
    <xsl:for-each select="//*[local-name() = 'dependency']">
      <xsl:value-of select="concat('dependency ', @id, ' ', @version, ' for ', ../@targetFramework)" />
      <xsl:if test="@include">
        <xsl:value-of select="concat(', include ', @include)" />
      </xsl:if>
      <xsl:if test="@exclude">
        <xsl:value-of select="concat(', exclude ', @exclude)" />
      </xsl:if>
      <xsl:value-of select="'&#10;'" />
    </xsl:for-each>
    <xsl:for-each select="//*[local-name() = 'frameworkReference']">
      <xsl:value-of select="concat('framework reference ', @name, ' for ', ../@targetFramework, '&#10;')" />
    </xsl:for-each>
    <xsl:for-each select="//*[local-name() = 'frameworkAssembly']">
      <xsl:value-of select="concat('framework assembly ', @assemblyName, ' for ', @targetFramework, '&#10;')" />
    </xsl:for-each>
  </xsl:template>
</xsl:stylesheet>
