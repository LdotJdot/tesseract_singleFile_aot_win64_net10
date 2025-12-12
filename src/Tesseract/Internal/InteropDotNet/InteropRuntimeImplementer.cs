//  Copyright (c) 2014 Andrey Akinshin
//  Project URL: https://github.com/AndreyAkinshin/InteropDotNet
//  Distributed under the MIT License: http://opensource.org/licenses/MIT
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Threading;

namespace InteropDotNet
{
    static class InteropRuntimeImplementer
    {
       

#region Main steps

        private static MethodItem[] BuildMethods(Type interfaceType)
        {
            var methodInfoArray = interfaceType.GetMethods();
            var methods = new MethodItem[methodInfoArray.Length];
            for (int i = 0; i < methodInfoArray.Length; i++)
            {
                methods[i] = new MethodItem { Info = methodInfoArray[i] };
                var attribute = GetDllImportAttribute(methodInfoArray[i]);
                if (attribute == null)
                    throw new Exception(string.Format("Method '{0}' of interface '{1}' should be marked with the DllImport attribute",
                        methodInfoArray[i].Name, interfaceType.Name));
                methods[i].DllImportAttribute = attribute;
            }
            return methods;
        }

      
#endregion

#region Reflection and emit helpers

        private static DllImportAttribute GetDllImportAttribute(MethodInfo methodInfo)
        {
            var attributes = methodInfo.GetCustomAttributes(typeof(DllImportAttribute), true);
            if (attributes.Length == 0)
                throw new Exception(string.Format("DllImportAttribute for method '{0}' not found", methodInfo.Name));
            return (DllImportAttribute)attributes[0];
        }

        private static void LdArg(ILGenerator ilGen, int index)
        {
            switch (index)
            {
                case 0:
                    ilGen.Emit(OpCodes.Ldarg_0);
                    break;
                case 1:
                    ilGen.Emit(OpCodes.Ldarg_1);
                    break;
                case 2:
                    ilGen.Emit(OpCodes.Ldarg_2);
                    break;
                case 3:
                    ilGen.Emit(OpCodes.Ldarg_3);
                    break;
                default:
                    ilGen.Emit(OpCodes.Ldarg, index);
                    break;
            }
        }

        private static MethodBuilder DefineMethod(TypeBuilder typeBuilder, string name,
           MethodAttributes attributes, Type returnType, LightParameterInfo[] infoArray)
        {
            var methodBuilder = typeBuilder.DefineMethod(name, attributes, returnType, GetParameterTypeArray(infoArray));
            for (int parameterIndex = 0; parameterIndex < infoArray.Length; parameterIndex++)
                methodBuilder.DefineParameter(parameterIndex + 1,
                    infoArray[parameterIndex].Attributes, infoArray[parameterIndex].Name);
            return methodBuilder;
        }

#endregion

#region Method helpers

        private class MethodItem
        {
            public MethodInfo Info { get; set; }
            public DllImportAttribute DllImportAttribute { get; set; }

            public Type DelegateType { get; set; }
            public FieldInfo FieldInfo { get; set; }

            public string Name { get { return Info.Name; } }
            public Type ReturnType { get { return Info.ReturnType; } }
        }

        private class LightParameterInfo
        {
            public LightParameterInfo(ParameterInfo info)
            {
                Type = info.ParameterType;
                Name = info.Name;
                Attributes = info.Attributes;
            }

            public LightParameterInfo(Type type, string name)
            {
                Type = type;
                Name = name;
                Attributes = ParameterAttributes.HasDefault;
            }

            public Type Type { get; private set; }
            public string Name { get; private set; }
            public ParameterAttributes Attributes { get; private set; }
        }

        private enum InfoArrayMode
        {
            Invoke, BeginInvoke, EndInvoke
        }

        private static LightParameterInfo[] GetParameterInfoArray(MethodInfo methodInfo, InfoArrayMode mode = InfoArrayMode.Invoke)
        {
            var parameters = methodInfo.GetParameters();
            var infoList = new List<LightParameterInfo>();
            for (int i = 0; i < parameters.Length; i++)
                if (mode != InfoArrayMode.EndInvoke || parameters[i].ParameterType.IsByRef)
                    infoList.Add(new LightParameterInfo(parameters[i]));
            if (mode == InfoArrayMode.BeginInvoke)
            {
                infoList.Add(new LightParameterInfo(typeof(AsyncCallback), "callback"));
                infoList.Add(new LightParameterInfo(typeof(object), "object"));
            }
            if (mode == InfoArrayMode.EndInvoke)
                infoList.Add(new LightParameterInfo(typeof(IAsyncResult), "result"));
            var infoArray = new LightParameterInfo[infoList.Count];
            for (int i = 0; i < infoList.Count; i++)
                infoArray[i] = infoList[i];
            return infoArray;
        }

        private static Type[] GetParameterTypeArray(LightParameterInfo[] infoArray)
        {
            var typeArray = new Type[infoArray.Length];
            for (int i = 0; i < infoArray.Length; i++)
                typeArray[i] = infoArray[i].Type;
            return typeArray;
        }

#endregion

#region Name helpers

        private static string GetAssemblyName(Type interfaceType)
        {
            return string.Format("InteropRuntimeImplementer.{0}Instance", GetSubstantialName(interfaceType));
        }

        private static string GetImplementationTypeName(string assemblyName, Type interfaceType)
        {
            return string.Format("{0}.{1}Implementation", assemblyName, GetSubstantialName(interfaceType));
        }

        private static string GetSubstantialName(Type interfaceType)
        {
            var name = interfaceType.Name;
            if (name.StartsWith("I"))
                name = name.Substring(1);
            return name;
        }

        private static string GetDelegateName(string assemblyName, MethodInfo methodInfo)
        {
            return string.Format("{0}.{1}Delegate", assemblyName, methodInfo.Name);
        }

#endregion
    }
}