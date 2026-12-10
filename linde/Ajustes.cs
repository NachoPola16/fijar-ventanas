using System;
using System.IO;
using System.Xml;

// Comportamientos que se pueden desactivar desde la ventana de Ajustes.
sealed class Ajustes {
    public bool Atajo = true, Orden = true, Monitores = true;
    public bool Todas;      // also record and recover windows that are not pinned

    public static Ajustes Cargar(string ruta) {
        var ajustes = new Ajustes();
        try {
            if (!File.Exists(ruta)) return ajustes;
            var doc = new XmlDocument { XmlResolver = null };
            doc.Load(ruta);
            ajustes.Atajo = doc.DocumentElement.GetAttribute("atajo") != "false";
            ajustes.Orden = doc.DocumentElement.GetAttribute("orden") != "false";
            ajustes.Monitores = doc.DocumentElement.GetAttribute("monitores") != "false";
            ajustes.Todas = doc.DocumentElement.GetAttribute("todas") == "true";
        } catch (Exception ex) { Principal.Log("No se pudieron leer los ajustes: " + ex.Message); }
        return ajustes;
    }

    public void Guardar(string ruta) {
        Directory.CreateDirectory(Path.GetDirectoryName(ruta));
        var doc = new XmlDocument();
        var raiz = doc.CreateElement("ajustes");
        raiz.SetAttribute("atajo", XmlConvert.ToString(Atajo));
        raiz.SetAttribute("orden", XmlConvert.ToString(Orden));
        raiz.SetAttribute("monitores", XmlConvert.ToString(Monitores));
        raiz.SetAttribute("todas", XmlConvert.ToString(Todas));
        doc.AppendChild(raiz);
        string temporal = ruta + ".tmp";
        doc.Save(temporal);
        if (File.Exists(ruta)) File.Replace(temporal, ruta, null);
        else File.Move(temporal, ruta);
    }
}
