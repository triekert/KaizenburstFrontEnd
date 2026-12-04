using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Fasetto.Word.Core
{


    /// <summary>
    /// A generic base class that wraps and exposes a data model for API transport responses.
    /// </summary>
    public abstract class BaseModelResult<T> where T : new()
    {
        private T mElement;

        public T Model
        {
            get => mElement ??= new T();
            set => mElement = value;
        }

        protected BaseModelResult()
        {
            mElement = new T();
        }

        protected BaseModelResult(T element)
        {
            mElement = element ?? new T();
        }
    }
}
