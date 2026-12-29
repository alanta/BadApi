namespace BadApi.XXE;

[System.Xml.Serialization.XmlRoot("user")]
public class XmlModel
{
    [System.Xml.Serialization.XmlText]
    public string User { get; set; } = string.Empty;
}