using UnityEngine;
using UnityEngine.UI;

namespace EcoElectry.Unity.Levels
{
    internal static class WorkshopManual
    {
        internal enum Plate { Gear, Batteries, Circuits, Ladder, Cable, Fuses, Frame, Stains }

        internal readonly struct Page
        {
            internal readonly string Title, Caption;
            internal readonly Plate Art;
            internal readonly string[] Steps;

            internal Page(string title,string caption,Plate art,string first,string second,string third)
            {
                Title = title;
                Caption = caption;
                Art = art;
                Steps = new[] {first,second,third};
            }
        }

        internal static readonly Page CableRepair = new("Reparación de cables","Recorte · Empalme · Continuidad",Plate.Cable,
            "Selecciona el alicate. Recorta las dos puntas quemadas.",
            "Selecciona el rollo y conecta el tramo nuevo en ambos extremos.",
            "Pon el selector en CONT. y coloca una punta del multímetro en cada extremo.");

        internal static readonly string[] OutletRepairSteps =
        {
            "Selecciona el destornillador y retira las dos fijaciones de la tapa.",
            "Recorta ambas puntas quemadas con el alicate. Conecta el tramo nuevo con el rollo.",
            "Ajusta los dos bornes flojos con el destornillador.",
            "Pon el multímetro en CONT. y mide entre ambos extremos del tramo.",
            "Coloca la tapa y aprieta sus dos fijaciones."
        };

        internal static readonly Page[] Routine =
        {
            new("Equipo y señales","Casco con cámara · Radio de campo",Plate.Gear,
                "Completa el equipo con casco, guantes y botas. La cámara de campo va montada en el casco.",
                "Pulsa C para comunicarte por radio. En el visor, B abre el ajuste de la señal de la cámara.",
                "Pulsa K para guardar una imagen. Encontrarás el fotograma en el álbum del estuche."),
            new("Linterna y baterías","Alojamientos de batería con la tapa levantada",Plate.Batteries,
                "Pulsa Tab, elige la linterna y abre el compartimento. Coloca los repuestos en A y B.",
                "Selecciona tensión continua en el multímetro. Usa las puntas para comparar la carga de las baterías.",
                "Confirma el montaje antes de salir. F equipa la linterna guardada y enciende o apaga el haz."),
            new("Aislar el circuito","Seccionador · Ramales · Estado de servicio",Plate.Circuits,
                "Apunta a la avería y mantén Q para registrarla. Con M la ubicas y con J consultas el siguiente paso.",
                "Ve a Limpieza y corta el ramal indicado. El seccionador general deja sin alimentación todo el tablero.",
                "Después de reparar, restablece el ramal para comprobar la avería en el registro de tareas."),
            new("Alumbrado y canaletas","Acceso al fluorescente con escalera portátil",Plate.Ladder,
                "Recoge un tubo o el alicate en Limpieza, según la avería que vayas a reparar.",
                "Recoge la escalera con E. Colócala sobre suelo plano, súbete con R y usa W o S para ajustar la altura.",
                "Apunta a la pieza aislada y pulsa E. Para un cable quemado se abrirá el visor de reparación."),
            CableRepair,
            new("Tomacorrientes","Tapa, bornes y continuidad",Plate.Cable,
                OutletRepairSteps[0], OutletRepairSteps[1] + " " + OutletRepairSteps[2],
                OutletRepairSteps[3] + " " + OutletRepairSteps[4]),
            new("Caja de fusibles","Multímetro en continuidad · Fusible F-02",Plate.Fuses,
                "Con el suministro cortado, toma el destornillador debajo del multímetro y retira los tornillos.",
                "Pon el selector en continuidad. Comprueba las tres ranuras. Un pitido indica paso y OL indica circuito abierto.",
                "Comprueba también el F-02 de repuesto. Sustituye el abierto, cierra la caja y restablece el suministro.")
        };

        internal static readonly Page Index = new("Anexo de campo","Encuadre recomendado · Sujeto centrado y completo",Plate.Frame,
            "El cuaderno de M-01 reservaba estas hojas para incidencias que no cabían en la orden del turno.",
            "Para recuperar una ficha, encuadra la aparición casi entera y centrada en el visor, y presiona K.",
            "Los encuadres parciales se guardan en el álbum. Cada ficha del anexo se incorpora con su propia evidencia.");

        internal static Page Appendix(string subject) => subject switch
        {
            "susurrador" => new("Susurrador","Entrada de campo",Plate.Frame,
                "Tras los primeros avistamientos del Vigía, tres partes repitieron la misma frase: alguien recorría el techo.",
                "El ruido llega por la unión de los muros. Al encontrarlo arriba, alúmbralo enseguida para obligarlo a retirarse.",
                "Si ya está sobre ti, aparta la vista de su rostro. Sal por el pasillo antes de volver a levantar la cámara."),
            "parca" => new("Parca","Entrada de campo",Plate.Frame,
                "En la última cinta del turno, el Vigilante del sector escribió: «Traje oscuro. Parecía alguien de aquí».",
                "La cara se distingue en la oscuridad. Mantén distancia, evita fijar la mirada y deja el haz fuera de su cuerpo.",
                "Las tres descripciones reaparecen en las cintas del mismo apagón. Los originales ya no están en el archivo."),
            _ => new("El Vigía","Entrada de campo",Plate.Frame,
                "La primera cinta lo situó al fondo del pasillo durante un apagón. La figura desaparecía al retomar la iluminación.",
                "Al máximo de miedo, conserva distancia y busca una zona iluminada para recuperar la cordura.",
                "Quedaron dos notas en la caja de la cinta: «arriba» y «no apuntar a la cara». Pertenecen a otras presencias.")
        };
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class WorkshopManualIllustration : MaskableGraphic
    {
        private static readonly Color32 Rust = new(143,66,49,255);
        private static readonly Color32 BrassStroke = new(139,106,57,255);
        private WorkshopManual.Plate page;
        private VertexHelper ink;
        private Vector2 size;

        internal WorkshopManual.Plate Page
        {
            set { page = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            ink = vertices;
            ink.Clear();
            size = rectTransform.rect.size;
            switch (page)
            {
                case WorkshopManual.Plate.Gear: Gear(); break;
                case WorkshopManual.Plate.Batteries: Batteries(); break;
                case WorkshopManual.Plate.Circuits: Circuits(); break;
                case WorkshopManual.Plate.Ladder: Ladder(); break;
                case WorkshopManual.Plate.Cable: Cable(); break;
                case WorkshopManual.Plate.Fuses: Fuses(); break;
                case WorkshopManual.Plate.Frame: Frame(); break;
                case WorkshopManual.Plate.Stains: Stains(); break;
            }
            ink = null;
        }

        private void Gear()
        {
            Color line = color;
            Trace(line,4,new(31,70),new(34,111),new(50,141),new(76,165),new(110,177),new(157,179),
                new(194,166),new(220,142),new(231,112),new(232,81));
            Trace(line,4,new(27,74),new(236,74),new(251,61),new(236,51),new(31,51),new(21,61),new(27,74));
            Trace(BrassStroke,2,new(80,54),new(84,34),new(126,24),new(168,32),new(181,55));
            Trace(line,3,new(61,131),new(87,152),new(123,162),new(162,162));
            Box(91,155,45,26,line,3);
            Box(104,179,79,36,line,3);
            Circle(new(163,198),12,line,3);
            Circle(new(163,198),5,BrassStroke,2);
            Box(316,56,99,115,line,3);
            Trace(line,5,new(330,172),new(330,220));
            Trace(line,3,new(390,171),new(390,188),new(406,188),new(406,171));
            Box(331,135,69,21,BrassStroke,2);
            for (int y=84;y<=119;y+=9) Trace(line,2,new(344,y),new(390,y));
            Trace(line,2,new(349,66),new(383,66));
            Trace(BrassStroke,2,new(31,20),new(231,20));
            Trace(BrassStroke,2,new(317,20),new(416,20));
        }

        private void Batteries()
        {
            Color line = color;
            Trace(line,3,new(32,91),new(119,91),new(136,106),new(412,106),new(444,77),new(415,50),new(87,50),new(34,70),new(32,91));
            Trace(line,3,new(144,111),new(146,161),new(172,184),new(422,184),new(416,109));
            Trace(line,2,new(160,161),new(182,171),new(407,171));
            Trace(line,2,new(55,78),new(90,63),new(129,63));
            for (int x=172; x<=290; x+=118)
            {
                Box(x,119,92,31,BrassStroke,3);
                Box(x+92,127,10,15,line,2);
                Trace(Rust,3,new(x+15,134),new(x+29,134));
                Trace(Rust,3,new(x+22,127),new(x+22,141));
                Trace(line,2,new(x+58,134),new(x+72,134));
                Arrow(new(x+50,204),new(x+50,158),BrassStroke);
            }
            Trace(line,3,new(34,83),new(20,83),new(20,57),new(45,53));
            Trace(BrassStroke,2,new(142,29),new(402,29));
        }

        private void Circuits()
        {
            Color line = color;
            Box(27,38,126,159,line,4);
            Dot(new(90,124),31,Rust);
            Trace(line,3,new(78,133),new(103,115));
            Trace(line,3,new(69,68),new(111,68));
            Trace(line,3,new(71,178),new(109,178));
            Arrow(new(168,121),new(213,121),BrassStroke);
            for (int i=0;i<3;i++)
            {
                float x=224+77*i;
                Box(x,55,63,117,line,3);
                Box(x+10,91,43,41,i == 1 ? Rust : BrassStroke,3);
                Trace(line,5,new(x+20,i == 1 ? 103 : 119),new(x+43,i == 1 ? 103 : 119));
                Trace(line,2,new(x+31,38),new(x+31,55));
                Trace(line,2,new(x+31,172),new(x+31,196));
            }
            Trace(line,4,new(237,196),new(451,196));
            Arrow(new(331,85),new(331,64),Rust);
            Trace(BrassStroke,2,new(225,38),new(443,38));
        }

        private void Ladder()
        {
            Color line = color;
            Trace(line,4,new(37,205),new(454,205),new(454,27),new(36,27));
            Box(192,177,192,14,line,3);
            Trace(line,3,new(206,177),new(210,163),new(363,163),new(370,177));
            Trace(Rust,3,new(305,175),new(299,166),new(307,163),new(302,154));
            Trace(line,5,new(113,28),new(212,156),new(243,156),new(302,28));
            Trace(line,5,new(176,28),new(243,156));
            Trace(line,3,new(138,62),new(191,62),new(278,65));
            Trace(line,3,new(161,92),new(208,92));
            Trace(line,3,new(183,120),new(224,120));
            Trace(line,3,new(203,146),new(238,146));
            Arrow(new(83,50),new(151,139),BrassStroke);
            for (int i=0;i<4;i++) Trace(BrassStroke,1.4f,new(408+i*10,27),new(417+i*10,38));
        }

        private void Fuses()
        {
            Color line = color;
            Box(30,35,139,172,line,4);
            Box(47,149,103,37,BrassStroke,3);
            Circle(new(99,105),23,line,3);
            Trace(line,4,new(99,105),new(115,120));
            Trace(Rust,2,new(131,111),new(135,102),new(131,93));
            Circle(new(64,55),8,line,3);
            Circle(new(135,55),8,Rust,3);
            Trace(line,3,new(64,44),new(64,24),new(221,24),new(221,85),new(250,103));
            Trace(Rust,3,new(135,45),new(135,12),new(436,12),new(436,84),new(394,106));
            Trace(line,6,new(217,77),new(242,98));
            Trace(Rust,6,new(428,78),new(403,100));
            Box(257,107,135,34,line,3);
            Box(282,107,86,34,BrassStroke,2);
            Trace(line,3,new(257,124),new(241,124));
            Trace(line,3,new(392,124),new(403,124));
            Arrow(new(291,169),new(291,145),BrassStroke);
            Arrow(new(362,169),new(362,145),BrassStroke);
            Trace(line,2,new(292,187),new(362,187));
        }

        private void Cable()
        {
            Box(28,75,430,88,color,3);
            Trace(color,9,new(59,119),new(164,119));
            Trace(color,9,new(320,119),new(427,119));
            Trace(BrassStroke,5,new(164,119),new(214,107),new(270,107),new(320,119));
            Circle(new(164,119),12,Rust,3);
            Circle(new(320,119),12,Rust,3);
            Arrow(new(111,202),new(154,139),color);
            Arrow(new(375,202),new(331,139),Rust);
        }

        private void Frame()
        {
            Color line = color;
            var origin = new Vector2(244,116);
            for (int y=-1;y<2;y+=2)
            for (int x=-1;x<2;x+=2)
            {
                var corner = origin+new Vector2(x*174,y*83);
                Trace(line,4,corner-new Vector2(x*44,0),corner,corner-new Vector2(0,y*29));
            }
            Circle(new(244,167),21,line,3);
            Trace(line,3,new(231,145),new(216,135),new(207,87),new(215,77),new(228,101),new(234,91),new(230,56),
                new(244,52),new(247,87),new(258,56),new(269,58),new(263,108),new(276,78),new(281,91),new(270,132),new(256,145));
            Trace(Rust,2,new(238,118),new(251,118));
            Trace(Rust,2,new(244,111),new(244,125));
            Trace(BrassStroke,2,new(349,115),new(315,115));
            Trace(BrassStroke,2,new(139,115),new(173,115));
        }

        private void Stains()
        {
            WornSpot(new(39,44),31,18,.36f);
            WornSpot(new(61,36),24,9,.18f);
            WornSpot(new(452,24),32,16,.22f);
            WornSpot(new(458,197),28,19,.25f);
            WornSpot(new(430,212),13,7,.29f);
            WornSpot(new(479,187),8,12,.19f);
            WornSpot(new(93,19),10,5,.35f);
            WornSpot(new(72,44),12,6,.13f);
            WornSpot(new(18,176),12,41,.12f);
            Trace(WithAlpha(color,.24f),1.1f,new(28,46),new(51,54),new(57,51),new(64,56),new(80,49),new(91,51));
            Trace(WithAlpha(color,.20f),1.1f,new(432,221),new(444,211),new(463,214),new(472,206),new(481,211));
        }

        private void WornSpot(Vector2 p,float rx,float ry,float alpha)
        {
            Color tint = WithAlpha(color,alpha);
            Vector2 last = p+new Vector2(rx,0);
            for (int i=1;i<=17;i++)
            {
                float angle = i*Mathf.PI*2f/17f;
                float ripple = 1f + Mathf.Sin(i*5.2f)*.22f;
                Vector2 next = p+new Vector2(Mathf.Cos(angle)*rx,Mathf.Sin(angle)*ry)*ripple;
                Triangle(p,last,next,tint);
                last = next;
            }
        }

        private static Color WithAlpha(Color value,float alpha) => new(value.r,value.g,value.b,alpha);

        private void Arrow(Vector2 from,Vector2 to,Color tint)
        {
            Vector2 back = (from-to).normalized;
            Vector2 side = new(-back.y,back.x);
            Segment(from,to,tint,2.8f);
            Trace(tint,2.8f,to+back*11f+side*6f,to,to+back*11f-side*6f);
        }

        private void Box(float x,float y,float width,float height,Color tint,float weight) =>
            Trace(tint,weight,new(x,y),new(x+width,y),new(x+width,y+height),new(x,y+height),new(x,y));

        private void Circle(Vector2 p,float radius,Color tint,float weight)
        {
            Vector2 last = p+Vector2.right*radius;
            for (int i=1;i<=24;i++)
            {
                float angle=i*Mathf.PI*2f/24f;
                Vector2 next=p+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                Segment(last,next,tint,weight);
                last=next;
            }
        }

        private void Dot(Vector2 p,float radius,Color tint)
        {
            Vector2 last = p+Vector2.right*radius;
            for (int i=1;i<=24;i++)
            {
                float angle = i*Mathf.PI*2f/24f;
                Vector2 next = p+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                Triangle(p,last,next,tint);
                last = next;
            }
        }

        private void Trace(Color tint,float weight,params Vector2[] points)
        {
            for(int i=1;i<points.Length;i++) Segment(points[i-1],points[i],tint,weight);
        }

        private void Segment(Vector2 from,Vector2 to,Color tint,float weight)
        {
            Vector2 delta = to - from;
            if (delta.sqrMagnitude < .001f) return;
            Vector2 off = new Vector2(-delta.y,delta.x).normalized * (weight*.5f);
            int offset = ink.currentVertCount;
            Vertex(from-off,tint); Vertex(from+off,tint); Vertex(to+off,tint); Vertex(to-off,tint);
            ink.AddTriangle(offset,offset+1,offset+2);
            ink.AddTriangle(offset,offset+2,offset+3);
        }

        private void Triangle(Vector2 a,Vector2 b,Vector2 c,Color tint)
        {
            int offset = ink.currentVertCount;
            Vertex(a,tint); Vertex(b,tint); Vertex(c,tint);
            ink.AddTriangle(offset,offset+1,offset+2);
        }

        private void Vertex(Vector2 position,Color tint) =>
            ink.AddVert(Vector2.Scale(position,new Vector2(size.x/488f,size.y/238f)),tint,Vector2.zero);
    }
}
